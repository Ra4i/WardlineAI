using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

// Stands in for the Python AI service's POST /score-risk, so the backend's
// submit → score → persist flow can be tested without running it.
//
// It answers with whatever the test configured rather than scoring anything:
// the scoring method is the AI service's own, and pytest tests it there. What
// belongs here is how this backend behaves given each possible answer.
public sealed class FakeAiService : HttpMessageHandler
{
    private readonly HttpStatusCode _status;
    private readonly object? _body;
    private readonly Exception? _transportFailure;

    private FakeAiService(HttpStatusCode status, object? body, Exception? transportFailure = null)
    {
        _status = status;
        _body = body;
        _transportFailure = transportFailure;
    }

    // The raw request bodies the backend sent, so a test can assert what was
    // actually forwarded rather than trusting that it was.
    public List<string> ObservedRequests { get; } = [];

    public int Calls => ObservedRequests.Count;

    public static FakeAiService Scoring(int score, string level, object? breakdown = null) =>
        new(HttpStatusCode.OK, new
        {
            score,
            level,
            breakdown = breakdown ?? new Dictionary<string, object>(),
        });

    // The service is up but cannot score these answers — an unknown dimension,
    // a value outside its scale. Identical on every retry.
    public static FakeAiService Refusing() =>
        new(HttpStatusCode.UnprocessableEntity, new { detail = "not a known risk dimension" });

    public static FakeAiService Failing(HttpStatusCode status = HttpStatusCode.InternalServerError) =>
        new(status, new { detail = "boom" });

    // Down, refused, or unresolvable: the case the pending-score state exists for.
    public static FakeAiService Unreachable() =>
        new(HttpStatusCode.OK, null, new HttpRequestException("Connection refused."));

    // Answers 200 with something that is not a score this backend can store.
    public static FakeAiService Returning(object body) => new(HttpStatusCode.OK, body);

    // Plan generation calls /score-risk for the breakdown and then
    // /generate-plan, so a handler serving both needs to answer per route.
    private FakeAiService? _planResponder;

    public int PlanCalls { get; private set; }

    // Chains a plan response onto a scoring one: this handler answers
    // /score-risk, the argument answers /generate-plan.
    public FakeAiService ThenPlanning(FakeAiService plans)
    {
        _planResponder = plans;
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);

        var isPlan = request.RequestUri!.AbsolutePath == "/generate-plan";

        if (isPlan)
        {
            PlanCalls++;
        }

        if (isPlan && _planResponder is not null)
        {
            _planResponder.ObservedRequests.Add(body);

            return _planResponder.Respond();
        }

        ObservedRequests.Add(body);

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

    // A plan as POST /generate-plan returns it.
    public static FakeAiService Planning(string title, params (string Title, int Day)[] tasks) =>
        new(HttpStatusCode.OK, new
        {
            title,
            level = "moderate",
            mode = "problem",
            days = 7,
            tasks = tasks.Select(task => new
            {
                templateId = task.Title.ToLowerInvariant().Replace(' ', '-'),
                title = task.Title,
                description = $"{task.Title} — какво значи на практика.",
                tag = "routine",
                dimension = (string?)null,
                dayOffset = task.Day,
            }),
        });

    // The answers the backend forwarded, parsed.
    public JsonElement LastRequest() =>
        JsonSerializer.Deserialize<JsonElement>(ObservedRequests[^1]);
}
