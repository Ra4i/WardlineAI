using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

// Stands in for the Python AI service's HTTP surface — task adaptation,
// diary analysis, risk prediction and chat — so those flows can be tested
// without running it.
//
// Scoring and plan generation are not among these any more: TASK-011's and
// TASK-012's methods both moved to this backend's own ScoringService and
// PlanGeneratorService, called in-process rather than over HTTP — see
// RiskAssessmentScoringTests.cs and PlanGeneratorServiceTests.cs. The
// Scoring() and Planning()/ThenPlanning() members below are kept only as
// generic base handlers and chaining points for tests still setting one up;
// their bodies go nowhere, because nothing ever calls /score-risk or
// /generate-plan any more.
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

    // Kept as a base handler for chaining — see the header comment. Its body
    // is never returned to anything, since no request ever reaches it.
    public static FakeAiService Scoring(int score, string level, object? breakdown = null) =>
        new(HttpStatusCode.OK, new
        {
            score,
            level,
            breakdown = breakdown ?? new Dictionary<string, object>(),
        });

    // A generic 422 body — kept for the same reason Scoring() is: some tests
    // still build one to chain other routes onto.
    public static FakeAiService Refusing() =>
        new(HttpStatusCode.UnprocessableEntity, new { detail = "not a known risk dimension" });

    public static FakeAiService Failing(HttpStatusCode status = HttpStatusCode.InternalServerError) =>
        new(status, new { detail = "boom" });

    // Down, refused, or unresolvable — still a real, exercised case for the
    // routes that do stay over HTTP (diary analysis, risk prediction, task
    // adaptation, chat), each leaving its own stored state exactly as it
    // found it rather than failing the request the user is waiting on.
    public static FakeAiService Unreachable() =>
        new(HttpStatusCode.OK, null, new HttpRequestException("Connection refused."));

    // Answers 200 with a body that is not usable for whatever route reads it.
    public static FakeAiService Returning(object body) => new(HttpStatusCode.OK, body);

    private FakeAiService? _planResponder;

    public int PlanCalls { get; private set; }

    // Chains a response onto the base handler at what used to be
    // /generate-plan. Kept only for tests that still build one; nothing
    // routes to it any more, so PlanCalls never advances in a real run — see
    // the header comment.
    public FakeAiService ThenPlanning(FakeAiService plans)
    {
        _planResponder = plans;
        return this;
    }

    // And adaptation onto both. A test that generates a plan and then adapts it
    // exercises all three routes through one handler, which is what the backend
    // actually does over a plan's life.
    private FakeAiService? _adaptResponder;

    public int AdaptCalls { get; private set; }

    public FakeAiService ThenAdapting(FakeAiService adaptations)
    {
        _adaptResponder = adaptations;
        return this;
    }

    // The bodies the backend sent to /adapt-tasks. The chained handler is the
    // one that recorded them, and a test only ever holds the outer handler, so
    // they are reached through it rather than by keeping both around.
    public List<string> AdaptRequests => _adaptResponder?.ObservedRequests ?? ObservedRequests;

    // And diary analysis onto the rest. A test that writes a diary and then
    // reads its insights goes through /analyze-diary only, but it shares a
    // handler with everything else the backend calls over a session's life.
    private FakeAiService? _diaryResponder;

    public int DiaryCalls { get; private set; }

    public FakeAiService ThenAnalysingDiary(FakeAiService analyses)
    {
        _diaryResponder = analyses;
        return this;
    }

    // The bodies the backend sent to /analyze-diary, reached through the outer
    // handler like AdaptRequests is.
    public List<string> DiaryRequests => _diaryResponder?.ObservedRequests ?? ObservedRequests;

    // And risk prediction onto the rest, the same way diary analysis is
    // chained on. TASK-021's nightly sweep calls /predict-risk on its own,
    // never alongside the other routes in one request, but the shared-handler
    // arrangement is kept for consistency with every other feature here.
    private FakeAiService? _riskResponder;

    public int PredictRiskCalls { get; private set; }

    public FakeAiService ThenPredictingRisk(FakeAiService predictions)
    {
        _riskResponder = predictions;
        return this;
    }

    // The bodies the backend sent to /predict-risk, reached through the outer
    // handler like DiaryRequests is.
    public List<string> PredictRiskRequests => _riskResponder?.ObservedRequests ?? ObservedRequests;

    // POST /chat — TASK-018's guided flow. A queue rather than one fixed
    // response, because a multi-turn test sends more than one turn and each
    // call to /chat is its own step through the flow with its own reply —
    // the second turn must not receive the first turn's answer again.
    private readonly Queue<object> _chatResponses = new();

    public int ChatCalls { get; private set; }

    public List<string> ChatRequests { get; } = [];

    // One turn as POST /chat returns it — the AI service's ordinary,
    // successful answer to the next call.
    public static FakeAiService ChattingTurn(
        string replyText,
        string nextNodeId,
        IEnumerable<(string Id, string Label)>? options = null,
        bool crisisFlag = false) =>
        new FakeAiService(HttpStatusCode.OK, null).ThenChattingTurn(replyText, nextNodeId, options, crisisFlag);

    // Queues one more turn, for the next /chat call after the ones already queued.
    public FakeAiService ThenChattingTurn(
        string replyText,
        string nextNodeId,
        IEnumerable<(string Id, string Label)>? options = null,
        bool crisisFlag = false)
    {
        _chatResponses.Enqueue(new
        {
            reply_text = replyText,
            options = (options ?? []).Select(option => new { id = option.Id, label = option.Label }),
            next_node_id = nextNodeId,
            emotion_tag = "neutral",
            crisis_flag = crisisFlag,
        });

        return this;
    }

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

        if (path == "/adapt-tasks")
        {
            AdaptCalls++;

            if (_adaptResponder is not null)
            {
                _adaptResponder.ObservedRequests.Add(body);

                return _adaptResponder.Respond();
            }
        }

        if (path == "/analyze-diary")
        {
            DiaryCalls++;

            if (_diaryResponder is not null)
            {
                _diaryResponder.ObservedRequests.Add(body);

                return _diaryResponder.Respond();
            }
        }

        if (path == "/predict-risk")
        {
            PredictRiskCalls++;

            if (_riskResponder is not null)
            {
                _riskResponder.ObservedRequests.Add(body);

                return _riskResponder.Respond();
            }
        }

        if (path == "/chat" && _chatResponses.Count > 0)
        {
            ChatCalls++;
            ChatRequests.Add(body);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(_chatResponses.Dequeue()),
            };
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
                templateId = Slug(task.Title),
                title = task.Title,
                description = $"{task.Title} — какво значи на практика.",
                tag = "routine",
                dimension = (string?)null,
                dayOffset = task.Day,
            }),
        });

    // A batch as POST /adapt-tasks returns it.
    //
    // direction and completionRate are what the AI service decided; this fake
    // does not decide anything, so they are given rather than derived. The
    // pytest suite covers which direction a history earns — what belongs here
    // is what the backend does with the answer.
    public static FakeAiService Adapting(
        string direction = "advance",
        double? completionRate = 1.0,
        params (string Title, int Day)[] tasks) =>
        new(HttpStatusCode.OK, new
        {
            level = "moderate",
            mode = "problem",
            direction,
            completionRate,
            tasks = tasks.Select(task => new
            {
                templateId = Slug(task.Title),
                title = task.Title,
                description = $"{task.Title} — какво значи на практика.",
                tag = "routine",
                dimension = (string?)null,
                effort = 2,
                dayOffset = task.Day,
                repeated = false,
            }),
        });

    // An adaptation with no tasks in it — the one answer the AI service promises
    // never to give, so the backend has to refuse it rather than store it.
    public static FakeAiService AdaptingWithNothing() =>
        new(HttpStatusCode.OK, new
        {
            level = "moderate",
            mode = "problem",
            direction = "steady",
            completionRate = (double?)null,
            tasks = Array.Empty<object>(),
        });

    // A reading as POST /analyze-diary returns it.
    //
    // What a given diary yields is the AI service's decision, and its pytest
    // suite is where "three high Fridays produce a Friday insight" is proved.
    // This fake decides nothing: it answers with whatever the test configured,
    // so what is under test here is what the backend does with each answer.
    public static FakeAiService AnalysingDiary(
        int entryCount,
        params (string Kind, string Statement, string Strategy)[] insights) =>
        new(HttpStatusCode.OK, new
        {
            status = "ok",
            entryCount,
            minimumEntries = 7,
            insights = insights.Select(insight => new
            {
                kind = insight.Kind,
                statement = insight.Statement,
                strategy = insight.Strategy,
                strength = 1.0,
            }),
        });

    // Enough diary to look at, and nothing found in it. Distinct from the state
    // below, and the two must stay distinguishable all the way to the screen.
    public static FakeAiService AnalysingDiaryWithNoPattern(int entryCount) =>
        AnalysingDiary(entryCount);

    // Too short a diary to say anything about — what the AI service answers for
    // someone who has been writing for three days.
    public static FakeAiService AnalysingDiaryAsTooShort(int entryCount, int minimumEntries = 7) =>
        new(HttpStatusCode.OK, new
        {
            status = "not_enough_data",
            entryCount,
            minimumEntries,
            insights = Array.Empty<object>(),
        });

    // A status this backend has never heard of, which must not be written into
    // a row and read back later by a screen with no idea what to render.
    public static FakeAiService AnalysingDiaryWithAnUnknownStatus() =>
        new(HttpStatusCode.OK, new
        {
            status = "probably_fine",
            entryCount = 21,
            minimumEntries = 7,
            insights = Array.Empty<object>(),
        });

    // A forecast as POST /predict-risk returns it.
    //
    // What a given bundle yields is the AI service's decision, and its pytest
    // suite is where "Friday craving after a conflict trigger yields matching
    // predictions" is proved. This fake decides nothing: it answers with
    // whatever the test configured, so what is under test here is what the
    // backend does with each answer.
    public static FakeAiService PredictingRisk(
        int entryCount, params (string Kind, string Statement, string Strategy)[] predictions) =>
        new(HttpStatusCode.OK, new
        {
            status = "ok",
            entryCount,
            minimumEntries = 14,
            predictions = predictions.Select(prediction => new
            {
                kind = prediction.Kind,
                statement = prediction.Statement,
                strategy = prediction.Strategy,
                strength = 1.0,
            }),
        });

    // Enough diary to forecast from, and nothing correlated in it. Distinct
    // from the state below, and the two must stay distinguishable all the way
    // to the screen.
    public static FakeAiService PredictingRiskWithNoPattern(int entryCount) =>
        PredictingRisk(entryCount);

    // Too little diary to forecast from — what the AI service answers when
    // the bundle's diary half is thinner than it needs, regardless of how
    // much chat or task history came with it.
    public static FakeAiService PredictingRiskAsTooShort(int entryCount, int minimumEntries = 14) =>
        new(HttpStatusCode.OK, new
        {
            status = "not_enough_data",
            entryCount,
            minimumEntries,
            predictions = Array.Empty<object>(),
        });

    // A status this backend has never heard of, which must not be written
    // into a row and read back later by a screen with no idea what to render.
    public static FakeAiService PredictingRiskWithAnUnknownStatus() =>
        new(HttpStatusCode.OK, new
        {
            status = "probably_fine",
            entryCount = 21,
            minimumEntries = 14,
            predictions = Array.Empty<object>(),
        });

    private static string Slug(string title) => title.ToLowerInvariant().Replace(' ', '-');

    // The answers the backend forwarded, parsed.
    public JsonElement LastRequest() =>
        JsonSerializer.Deserialize<JsonElement>(ObservedRequests[^1]);
}
