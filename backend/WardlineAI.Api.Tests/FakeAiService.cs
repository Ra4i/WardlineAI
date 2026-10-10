using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

public sealed class FakeAiService : HttpMessageHandler
{
    private readonly HttpStatusCode _status;
    private readonly object? _body;
    private readonly Exception? _transportFailure;
    private readonly bool _hangs;

    private FakeAiService(
        HttpStatusCode status, object? body, Exception? transportFailure = null, bool hangs = false)
    {
        _status = status;
        _body = body;
        _transportFailure = transportFailure;
        _hangs = hangs;
    }

    public List<string> ObservedRequests { get; } = [];

    public int Calls => ObservedRequests.Count;

    public static FakeAiService Scoring(int score, string level, object? breakdown = null) =>
        new(HttpStatusCode.OK, new
        {
            score,
            level,
            breakdown = breakdown ?? new Dictionary<string, object>(),
        });

    public static FakeAiService Refusing() =>
        new(HttpStatusCode.UnprocessableEntity, new { detail = "not a known risk dimension" });

    public static FakeAiService Failing(HttpStatusCode status = HttpStatusCode.InternalServerError) =>
        new(status, new { detail = "boom" });

    public static FakeAiService Unreachable() =>
        new(HttpStatusCode.OK, null, new HttpRequestException("Connection refused."));

    // Never answers: only the HttpClient timeout (or the caller) ends the request.
    public static FakeAiService Hanging() => new(HttpStatusCode.OK, null, hangs: true);

    public static FakeAiService Returning(object body) => new(HttpStatusCode.OK, body);

    private FakeAiService? _planResponder;

    public int PlanCalls { get; private set; }

    public FakeAiService ThenPlanning(FakeAiService plans)
    {
        _planResponder = plans;
        return this;
    }

    private FakeAiService? _riskResponder;

    public int PredictRiskCalls { get; private set; }

    public FakeAiService ThenPredictingRisk(FakeAiService predictions)
    {
        _riskResponder = predictions;
        return this;
    }

    public List<string> PredictRiskRequests => _riskResponder?.ObservedRequests ?? ObservedRequests;

    private FakeAiService? _emotionResponder;

    public int ClassifyEmotionCalls { get; private set; }

    public FakeAiService ThenClassifyingEmotion(FakeAiService classifications)
    {
        _emotionResponder = classifications;
        return this;
    }

    public List<string> ClassifyEmotionRequests => _emotionResponder?.ObservedRequests ?? ObservedRequests;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);

        var path = request.RequestUri!.AbsolutePath;

        if (path == "/generate-plan")
        {
            PlanCalls++;

            if (_planResponder is not null)
            {
                _planResponder.ObservedRequests.Add(body);

                return _planResponder.Respond();
            }
        }

        if (path == "/predict-risk-ml")
        {
            PredictRiskCalls++;

            if (_riskResponder is not null)
            {
                _riskResponder.ObservedRequests.Add(body);

                return _riskResponder.Respond();
            }
        }

        if (path == "/classify-emotion")
        {
            ClassifyEmotionCalls++;

            if (_emotionResponder is not null)
            {
                _emotionResponder.ObservedRequests.Add(body);

                return _emotionResponder.Respond();
            }
        }

        ObservedRequests.Add(body);

        if (_hangs)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        return Respond();
    }

    private HttpResponseMessage Respond()
    {
        if (_transportFailure is not null)
        {
            throw _transportFailure;
        }

        return new HttpResponseMessage(_status)
        {
            Content = _body is null ? null : JsonContent.Create(_body),
        };
    }

    public static FakeAiService Planning(string title, params (string Title, int Day)[] tasks) =>
        new(HttpStatusCode.OK, new
        {
            title,
            level = "moderate",
            mode = "problem",
            days = 7,
            tasks = tasks.Select(task => new
            {
                templateId = Slug(task.Title),
                title = task.Title,
                description = $"{task.Title} — какво значи на практика.",
                tag = "routine",
                dimension = (string?)null,
                dayOffset = task.Day,
            }),
        });

    public static FakeAiService PredictingRisk(
        int daysProvided,
        string prediction = "elevated_risk",
        double confidence = 0.72,
        string strategy = "Довърши поне една малка задача днес и сподели как се чувстваш.") =>
        new(HttpStatusCode.OK, new
        {
            status = "ok",
            daysProvided,
            minimumDays = 14,
            prediction,
            confidence,
            strategy,
        });

    public static FakeAiService PredictingRiskAsTooShort(int daysProvided, int minimumDays = 14) =>
        new(HttpStatusCode.OK, new
        {
            status = "not_enough_data",
            daysProvided,
            minimumDays,
        });

    public static FakeAiService PredictingRiskWithAnUnknownStatus() =>
        new(HttpStatusCode.OK, new
        {
            status = "probably_fine",
            daysProvided = 21,
            minimumDays = 14,
        });

    public static FakeAiService PredictingRiskWithoutAStrategy(
        int daysProvided, string prediction = "elevated_risk", double confidence = 0.6) =>
        new(HttpStatusCode.OK, new
        {
            status = "ok",
            daysProvided,
            minimumDays = 14,
            prediction,
            confidence,
            strategy = "   ",
        });

    public static FakeAiService ClassifyingEmotion(string tag, double confidence = 0.9) =>
        new(HttpStatusCode.OK, new { tag, confidence });

    private static string Slug(string title) => title.ToLowerInvariant().Replace(' ', '-');

    public JsonElement LastRequest() =>
        JsonSerializer.Deserialize<JsonElement>(ObservedRequests[^1]);
}
