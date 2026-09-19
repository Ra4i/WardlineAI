using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

// Stands in for the Python AI service's HTTP surface — risk prediction and
// emotion classification — so those flows can be tested without running it.
//
// Scoring, plan generation, task adaptation and diary insights are not among
// these any more: TASK-011's, TASK-012's, TASK-013's and TASK-015's methods
// all moved to this backend's own ScoringService, PlanGeneratorService,
// TaskAdaptationLogic and DiaryInsightsAnalyzer, called in-process rather
// than over HTTP — see RiskAssessmentScoringTests.cs,
// PlanGeneratorServiceTests.cs, TaskAdaptationTests.cs and
// DiaryInsightsAnalyzerTests.cs. Chat (TASK-018/020) has moved the other
// way: its reply now comes from an in-house dialogue engine (see
// DialogueEngineService) with no model or network call behind it at all, and
// only its emotion-tagging call to ai-service's /classify-emotion (TASK-034)
// still comes through here. The Scoring() and Planning()/ThenPlanning() members below are kept
// only as generic base handlers and chaining points for tests still setting
// one up; their bodies go nowhere, because nothing ever calls /score-risk or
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
    // routes that do stay over HTTP (diary analysis, risk prediction,
    // emotion classification), each leaving its own stored state exactly as
    // it found it rather than failing the request the user is waiting on.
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

    // And risk prediction onto the rest. TASK-021's nightly sweep calls
    // /predict-risk-ml on its own, never alongside the other routes in one
    // request, but the shared-handler arrangement is kept for consistency
    // with every other feature here.
    private FakeAiService? _riskResponder;

    public int PredictRiskCalls { get; private set; }

    public FakeAiService ThenPredictingRisk(FakeAiService predictions)
    {
        _riskResponder = predictions;
        return this;
    }

    // The bodies the backend sent to /predict-risk-ml, reached through the
    // outer handler like ClassifyEmotionRequests below is.
    public List<string> PredictRiskRequests => _riskResponder?.ObservedRequests ?? ObservedRequests;

    // And emotion classification (TASK-034) onto the rest — the one ai-service
    // call chat still makes, to tag the user's own message; see
    // ChatTurnOrchestrator.
    private FakeAiService? _emotionResponder;

    public int ClassifyEmotionCalls { get; private set; }

    public FakeAiService ThenClassifyingEmotion(FakeAiService classifications)
    {
        _emotionResponder = classifications;
        return this;
    }

    // The bodies the backend sent to /classify-emotion, reached through the
    // outer handler like PredictRiskRequests above is.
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

    // A forecast as POST /predict-risk-ml returns it — a single
    // classification, not a list: the trained model always resolves an "ok"
    // bundle to exactly one of RiskPredictionCategories, never to "no
    // pattern found" the way the retired rule-based detectors could.
    //
    // What a given bundle yields is the AI service's decision, and its
    // pytest suite (test_predict_risk_ml_endpoint.py) is where "a rich
    // synthetic history yields a valid category and a strategy" is proved.
    // This fake decides nothing: it answers with whatever the test
    // configured, so what is under test here is what the backend does with
    // each answer.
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

    // Too little diary to forecast from — what the AI service answers when
    // the bundle's diary half is thinner than it needs, regardless of how
    // much chat or task history came with it. No prediction/confidence/
    // strategy at all, mirroring RiskAssessment.as_dict()'s own conditional
    // inclusion.
    public static FakeAiService PredictingRiskAsTooShort(int daysProvided, int minimumDays = 14) =>
        new(HttpStatusCode.OK, new
        {
            status = "not_enough_data",
            daysProvided,
            minimumDays,
        });

    // A status this backend has never heard of, which must not be written
    // into a row and read back later by a screen with no idea what to render.
    public static FakeAiService PredictingRiskWithAnUnknownStatus() =>
        new(HttpStatusCode.OK, new
        {
            status = "probably_fine",
            daysProvided = 21,
            minimumDays = 14,
        });

    // An "ok" reading missing its strategy — the AI service promises the
    // three always arrive together; getting one without a usable strategy
    // means something over there is wrong, and AiServiceClient refuses it
    // rather than storing a category nobody can act on.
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

    // A tag as POST /classify-emotion returns it.
    public static FakeAiService ClassifyingEmotion(string tag, double confidence = 0.9) =>
        new(HttpStatusCode.OK, new { tag, confidence });

    private static string Slug(string title) => title.ToLowerInvariant().Replace(' ', '-');

    // The answers the backend forwarded, parsed.
    public JsonElement LastRequest() =>
        JsonSerializer.Deserialize<JsonElement>(ObservedRequests[^1]);
}
