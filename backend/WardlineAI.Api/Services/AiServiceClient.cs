using System.Net.Http.Json;
using WardlineAI.Api.Services.Chat;
using WardlineAI.Api.Services.Diary;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Services;

// Typed client for the Python AI service. Registered through
// IHttpClientFactory — never construct an HttpClient directly.
public sealed class AiServiceClient(HttpClient httpClient, ILogger<AiServiceClient> logger)
{
    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync("/health", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    // Scores a completed questionnaire, or returns null if it could not be
    // scored right now.
    //
    // Null rather than an exception because the caller's job is to keep the
    // submission working: the answers are already stored, and a scoring service
    // that is down must leave the assessment visibly pending rather than fail
    // the request the user is waiting on. Everything that went wrong is logged
    // here so "pending" is never a silent outcome.
    public async Task<RiskScoreResult?> ScoreRiskAsync(
        IReadOnlyList<StoredAnswer> answers,
        CancellationToken cancellationToken = default)
    {
        var request = new ScoreRiskRequest(
        [
            .. answers.Select(answer => new ScoreRiskAnswer(
                answer.QuestionId,
                answer.Dimension,
                answer.Value,
                answer.Label)),
        ]);

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/score-risk", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                // A 422 means the answers themselves cannot be scored — an
                // unknown dimension, a value outside the scale it knows. That
                // will fail identically on every retry, so it is logged as the
                // different problem it is.
                logger.LogError(
                    "The AI service refused to score an assessment with {StatusCode}. "
                    + "The assessment stays pending.",
                    (int)response.StatusCode);

                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<RiskScoreResult>(cancellationToken);

            if (result is null || !RiskLevels.IsScoredLevel(result.Level))
            {
                // A level this backend does not recognise would otherwise be
                // written straight into risk_level and read back later as a
                // clinical judgement nobody here can interpret.
                logger.LogError(
                    "The AI service returned an unusable risk level '{Level}'. "
                    + "The assessment stays pending.",
                    result?.Level);

                return null;
            }

            return result;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            // Unreachable, refused, or slower than the configured timeout.
            // TaskCanceledException covers the timeout; a genuine caller
            // cancellation is rethrown below rather than logged as a fault.
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(
                exception,
                "The AI service could not be reached to score an assessment. "
                + "The assessment stays pending.");

            return null;
        }
    }

    // Chooses the next batch of tasks from how the user's recent ones went, or
    // returns null if the service could not choose one.
    //
    // Null rather than an exception, as with the other two calls, but the
    // consequence here is the mildest of the three: nothing is appended and the
    // plan stays exactly as it was. There is deliberately no fallback batch —
    // FallbackPlan exists because an empty plan screen is unacceptable, whereas
    // a plan that did not grow tonight is invisible to its owner. Inventing
    // tasks locally to fill a gap nobody would notice would be the worse trade,
    // because this backend does not know what makes a task harder or gentler.
    public async Task<AdaptedTasks?> AdaptTasksAsync(
        string level,
        UserMode mode,
        IReadOnlyList<TaskCompletionRecord> history,
        CancellationToken cancellationToken = default)
    {
        var request = new AdaptTasksRequest(level, UserModes.ToWire(mode), history);

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/adapt-tasks", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "The AI service refused to adapt tasks with {StatusCode}. "
                    + "The plan is left as it is.",
                    (int)response.StatusCode);

                return null;
            }

            var adapted = await response.Content.ReadFromJsonAsync<AdaptedTasks>(cancellationToken);

            // An empty batch is the one answer the AI service promises never to
            // give: running out of new material makes it repeat a category
            // rather than return nothing. Getting one anyway means something
            // over there is wrong, so it is refused rather than stored as a
            // night on which the plan silently did not move.
            if (adapted is null || adapted.Tasks.Count == 0)
            {
                logger.LogError(
                    "The AI service returned an unusable adaptation ({TaskCount} tasks). "
                    + "The plan is left as it is.",
                    adapted?.Tasks.Count ?? 0);

                return null;
            }

            if (adapted.Tasks.Any(task => string.IsNullOrWhiteSpace(task.Title)))
            {
                // A blank row on someone's plan screen is worse than no row.
                logger.LogError(
                    "The AI service returned an adaptation containing a task with no title. "
                    + "The plan is left as it is.");

                return null;
            }

            return adapted;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(
                exception,
                "The AI service could not be reached to adapt tasks. The plan is left as it is.");

            return null;
        }
    }

    // Reads a batch of diary entries and returns what the AI service made of
    // them, or null if it could not be asked.
    //
    // Null rather than an exception, as with the other three, and here the
    // consequence is the mildest of the lot: the stored reading stands and the
    // screen shows what it showed yesterday. There is deliberately no local
    // fallback. FallbackPlan exists because an empty plan screen is
    // unacceptable; an insight this backend invented would be a claim about a
    // person's own weeks made by code that has never looked at their diary,
    // which is worse than showing nothing.
    public async Task<DiaryAnalysis?> AnalyzeDiaryAsync(
        IReadOnlyList<AnalyzeDiaryEntry> entries,
        CancellationToken cancellationToken = default)
    {
        var request = new AnalyzeDiaryRequest(entries);

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/analyze-diary", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "The AI service refused to analyse a diary with {StatusCode}. "
                    + "The stored insights stand.",
                    (int)response.StatusCode);

                return null;
            }

            var analysis = await response.Content.ReadFromJsonAsync<DiaryAnalysis>(cancellationToken);

            if (analysis is null || !DiaryInsightStatuses.IsKnown(analysis.Status))
            {
                // A status this backend does not recognise would otherwise be
                // written into the row and read back by a screen that has no
                // idea what to render for it.
                logger.LogError(
                    "The AI service returned an unusable diary analysis status '{Status}'. "
                    + "The stored insights stand.",
                    analysis?.Status);

                return null;
            }

            // An empty insight list is NOT an error here, unlike an empty plan
            // or an empty adaptation. A diary with no pattern in it is the
            // ordinary case, and the honest answer is to store the fact that
            // nothing was found.
            return analysis;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(
                exception,
                "The AI service could not be reached to analyse a diary. "
                + "The stored insights stand.");

            return null;
        }
    }

    // Generates an action plan for a scored assessment, or returns null if the
    // service could not produce one.
    //
    // Null rather than an exception for the same reason as scoring, but with a
    // different consequence: the caller substitutes FallbackPlan, so the user
    // still gets a list of concrete tasks. Every failure is logged, because a
    // fallback plan silently replacing a personalised one is exactly the kind
    // of degradation that should be visible in the logs.
    public async Task<GeneratedPlan?> GeneratePlanAsync(
        string level,
        UserMode mode,
        IReadOnlyDictionary<string, RiskScoreDimension> breakdown,
        CancellationToken cancellationToken = default)
    {
        var request = new GeneratePlanRequest(level, UserModes.ToWire(mode), breakdown);

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/generate-plan", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "The AI service refused to generate a plan with {StatusCode}. "
                    + "Falling back to the built-in task set.",
                    (int)response.StatusCode);

                return null;
            }

            var plan = await response.Content.ReadFromJsonAsync<GeneratedPlan>(cancellationToken);

            // A plan with no tasks is the one outcome worse than no plan: it
            // would be stored, fetched, and shown as an empty screen.
            if (plan is null || plan.Tasks.Count == 0 || string.IsNullOrWhiteSpace(plan.Title))
            {
                logger.LogError(
                    "The AI service returned an unusable plan ({TaskCount} tasks). "
                    + "Falling back to the built-in task set.",
                    plan?.Tasks.Count ?? 0);

                return null;
            }

            return plan;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(
                exception,
                "The AI service could not be reached to generate a plan. "
                + "Falling back to the built-in task set.");

            return null;
        }
    }

    // Forecasts risk from a bundle of diary, chat and task history, or
    // returns null if it could not be asked.
    //
    // Null rather than an exception, as with AnalyzeDiaryAsync, and the
    // consequence here is exactly as mild: the stored forecast stands and
    // the screen shows what it showed at the last nightly run. There is
    // deliberately no local fallback — a prediction this backend invented
    // would be a claim about a person's own days made by code that has
    // never looked at them, which is worse than showing nothing.
    public async Task<RiskPredictionResult?> PredictRiskAsync(
        IReadOnlyList<PredictRiskDiaryEntry> diary,
        IReadOnlyList<PredictRiskChatSignal> chat,
        IReadOnlyList<PredictRiskTaskSignal> tasks,
        CancellationToken cancellationToken = default)
    {
        var request = new PredictRiskRequest(diary, chat, tasks);

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/predict-risk", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "The AI service refused to predict risk with {StatusCode}. "
                    + "The stored forecast stands.",
                    (int)response.StatusCode);

                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<RiskPredictionResult>(cancellationToken);

            if (result is null || !RiskPredictionStatuses.IsKnown(result.Status))
            {
                // A status this backend does not recognise would otherwise be
                // written into the row and read back by a screen that has no
                // idea what to render for it.
                logger.LogError(
                    "The AI service returned an unusable risk prediction status '{Status}'. "
                    + "The stored forecast stands.",
                    result?.Status);

                return null;
            }

            // An empty prediction list is NOT an error here, the same as an
            // empty insight list is not one for diary analysis: a bundle with
            // no correlation in it is the ordinary case.
            return result;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(
                exception,
                "The AI service could not be reached to predict risk. The stored forecast stands.");

            return null;
        }
    }

    // One turn of the guided companion chat (TASK-018) — a lookup into the
    // AI service's data-driven flow, never a call to an external model.
    // Null rather than an exception, as with every other call this client
    // makes: the caller's job is to show a calm, worded failure and the
    // crisis-resources link rather than let a raw exception reach someone
    // mid-conversation.
    public async Task<ChatTurnResult?> AdvanceChatAsync(
        string persona,
        string? currentNodeId,
        string? optionId,
        string? freeText,
        CancellationToken cancellationToken = default)
    {
        var request = new ChatTurnRequest(persona, currentNodeId, optionId, freeText);

        try
        {
            using var response = await httpClient.PostAsJsonAsync("/chat", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "The AI service refused a chat turn with {StatusCode}.", (int)response.StatusCode);

                return null;
            }

            var turn = await response.Content.ReadFromJsonAsync<ChatTurnResult>(cancellationToken);

            if (turn is null || string.IsNullOrWhiteSpace(turn.ReplyText) || string.IsNullOrWhiteSpace(turn.NextNodeId))
            {
                // A reply with nothing to say or nowhere to resume from is
                // the one answer this endpoint promises never to give — see
                // app/chat_flow.py, which always resolves to a real node.
                logger.LogError("The AI service returned an unusable chat turn.");

                return null;
            }

            return turn;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(exception, "The AI service could not be reached to advance a chat turn.");

            return null;
        }
    }
}
