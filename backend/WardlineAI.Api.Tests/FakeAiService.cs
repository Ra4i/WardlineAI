using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

public sealed class FakeAiService : HttpMessageHandler
{
    private readonly HttpStatusCode _status;
    private readonly object? _body;
    private readonly Exception? _transportFailure;
    private readonly bool _hangs;
    private readonly string? _ndjson;
    private readonly bool _holdsStreamOpen;

    private FakeAiService(
        HttpStatusCode status,
        object? body,
        Exception? transportFailure = null,
        bool hangs = false,
        string? ndjson = null,
        bool holdsStreamOpen = false)
    {
        _status = status;
        _body = body;
        _transportFailure = transportFailure;
        _hangs = hangs;
        _ndjson = ndjson;
        _holdsStreamOpen = holdsStreamOpen;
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

    // POST /chat and POST /summarize. Without a responder of their own they
    // answer 404 and are not counted in ObservedRequests, so a test written
    // before the chat had a model sees the reply bank and its old call counts.
    private FakeAiService? _chatResponder;

    public List<string> ChatRequests { get; } = [];

    public FakeAiService ThenChatting(FakeAiService chat)
    {
        _chatResponder = chat;
        return this;
    }

    private FakeAiService? _summaryResponder;

    public List<string> SummarizeRequests { get; } = [];

    public FakeAiService ThenSummarizing(FakeAiService summaries)
    {
        _summaryResponder = summaries;
        return this;
    }

    public JsonElement LastChatRequest() => JsonSerializer.Deserialize<JsonElement>(ChatRequests[^1]);

    public JsonElement LastSummarizeRequest() => JsonSerializer.Deserialize<JsonElement>(SummarizeRequests[^1]);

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

        if (path == "/chat")
        {
            ChatRequests.Add(body);

            return _chatResponder is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : await _chatResponder.RespondAsync(cancellationToken);
        }

        if (path == "/summarize")
        {
            SummarizeRequests.Add(body);

            return _summaryResponder is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : await _summaryResponder.RespondAsync(cancellationToken);
        }

        ObservedRequests.Add(body);

        return await RespondAsync(cancellationToken);
    }

    private async Task<HttpResponseMessage> RespondAsync(CancellationToken cancellationToken)
    {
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

        if (_ndjson is not null)
        {
            return new HttpResponseMessage(_status) { Content = NdjsonContent(_ndjson, _holdsStreamOpen) };
        }

        return new HttpResponseMessage(_status)
        {
            Content = _body is null ? null : JsonContent.Create(_body),
        };
    }

    // A held-open stream sends its lines and then nothing, like a model that
    // stalls mid-reply; only the reader's own deadline ends it.
    private static HttpContent NdjsonContent(string lines, bool holdOpen)
    {
        if (!holdOpen)
        {
            return new StringContent(lines, Encoding.UTF8, "application/x-ndjson");
        }

        var pipe = new Pipe();
        pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes(lines)).AsTask().GetAwaiter().GetResult();

        return new StreamContent(pipe.Reader.AsStream());
    }

    private static string Line(object payload) => JsonSerializer.Serialize(payload) + "\n";

    private static string Deltas(string[] deltas) => string.Concat(deltas.Select(delta => Line(new { delta })));

    // POST /chat streaming these pieces of text, then the done marker.
    public static FakeAiService Chatting(params string[] deltas) =>
        new(HttpStatusCode.OK, null, ndjson: Deltas(deltas) + Line(new { done = true }));

    // POST /chat streaming these pieces, then reporting a failure.
    public static FakeAiService ChattingThenBreakingOff(params string[] deltas) =>
        new(HttpStatusCode.OK, null, ndjson: Deltas(deltas) + Line(new { error = "stream_failed" }));

    // POST /chat streaming these pieces, then going silent with the stream open.
    public static FakeAiService ChattingThenStalling(params string[] deltas) =>
        new(HttpStatusCode.OK, null, ndjson: Deltas(deltas), holdsStreamOpen: true);

    // POST /chat finishing without saying anything.
    public static FakeAiService ChattingEmpty() => new(HttpStatusCode.OK, null, ndjson: Line(new { done = true }));

    public static FakeAiService Summarizing(string summary) => new(HttpStatusCode.OK, new { summary });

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
        new(HttpStatusCode.OK, new { tag, confidence, crisisTier = CrisisTiers.None });

    // The classifier's answer including its crisis tier: "soft" is the band
    // that gets the check-in line but no 112 pointer, "full" is treated like a
    // keyword hit.
    public static FakeAiService ClassifyingEmotion(string tag, string crisisTier, double confidence = 0.9) =>
        new(HttpStatusCode.OK, new { tag, confidence, crisisTier });

    // An ai-service that answers without the field at all, as an older one would.
    public static FakeAiService ClassifyingEmotionWithoutATier(string tag) =>
        new(HttpStatusCode.OK, new { tag, confidence = 0.9 });

    private static string Slug(string title) => title.ToLowerInvariant().Replace(' ', '-');

    public JsonElement LastRequest() =>
        JsonSerializer.Deserialize<JsonElement>(ObservedRequests[^1]);
}
