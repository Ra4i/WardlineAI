using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// TASK-033's first walk: the recovery loop, start to finish, against a real
// Postgres and the real AI service (see AiServiceFixture) rather than
// FakeAiService — no external LLM sits behind scoring or planning, so there
// is nothing to mock there. Only the shape of one visit through the loop is
// asserted here; each step's own edge cases already have a feature-level
// suite (RiskAssessmentEndpointTests, ActionPlanEndpointTests,
// ActionPlanTaskCompletionTests, DiaryEntriesEndpointTests,
// ProgressRollupTests) and are not repeated.
[Collection(nameof(EndToEndCollection))]
public class RecoveryLoopEndToEndTests(PostgresFixture postgres, AiServiceFixture aiService)
{
    [Fact]
    public async Task Anonymous_session_through_a_days_progress_snapshot()
    {
        using var factory = CreateFactory();
        var client = factory.CreateClient();

        // ---- Anonymous session ---------------------------------------------
        var sessionResponse = await client.PostAsync("/session", null);
        Assert.Equal(HttpStatusCode.Created, sessionResponse.StatusCode);

        var session = await sessionResponse.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(session);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.SessionToken);
        var userId = Guid.Parse(session.UserId);

        // ---- Select a mode ---------------------------------------------------
        var modeResponse = await client.PatchAsJsonAsync("/profile/mode", new { mode = UserModes.Problem });
        modeResponse.EnsureSuccessStatusCode();

        // ---- Submit the risk assessment, scored by the real AI service -------
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>("/risk-assessment/questions");
        Assert.NotNull(questions);
        Assert.NotEmpty(questions.Questions);

        // The worst option on every question, so scoring has something
        // real to weigh rather than every answer landing on the same value.
        var answers = questions.Questions
            .Select(question => new { questionId = question.Id, value = question.Options[^1].Value })
            .ToArray();

        var submitResponse = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
        Assert.Equal(HttpStatusCode.Created, submitResponse.StatusCode);

        var submitted = await submitResponse.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();
        Assert.NotNull(submitted);

        // The real AI service, actually reached: a score and a recognised
        // level, neither invented by this backend.
        Assert.True(submitted.Scored);
        Assert.NotNull(submitted.Score);
        Assert.InRange(submitted.Score.Value, 0, 100);
        Assert.True(RiskLevels.IsScoredLevel(submitted.Level));

        // ---- The generated action plan ----------------------------------------
        var planResponse = await client.PostAsync($"/action-plans/generate/{submitted.AssessmentId}", null);
        Assert.Equal(HttpStatusCode.Created, planResponse.StatusCode);

        var plan = await planResponse.Content.ReadFromJsonAsync<ActionPlanResponse>();
        Assert.NotNull(plan);
        Assert.Equal(ActionPlanStatuses.Active, plan.Status);
        Assert.False(string.IsNullOrWhiteSpace(plan.Title));
        Assert.NotEmpty(plan.Tasks);

        // ---- Complete a task -----------------------------------------------
        var task = plan.Tasks[0];
        var completeResponse = await client.PatchAsync($"/action-plan-tasks/{task.TaskId}/complete", null);
        completeResponse.EnsureSuccessStatusCode();

        var completed = await completeResponse.Content.ReadFromJsonAsync<ActionPlanTaskResponse>();
        Assert.NotNull(completed);
        Assert.True(completed.IsCompleted);

        // ---- Save a diary entry ---------------------------------------------
        var diaryResponse = await client.PostAsJsonAsync("/diary-entries", new
        {
            mood = 4,
            craving = 3,
            usedToday = false,
            note = "Ден с малка стъпка напред.",
        });
        Assert.Equal(HttpStatusCode.Created, diaryResponse.StatusCode);

        var diaryEntry = await diaryResponse.Content.ReadFromJsonAsync<DiaryEntryResponse>();
        Assert.NotNull(diaryEntry);

        // ---- The day's progress snapshot reflects all of it -------------------
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ProgressRollupService>().RollUpDayAsync(today);
        }

        await using var context = postgres.CreateContext();
        var snapshot = await context.ProgressSnapshots
            .SingleAsync(row => row.UserId == userId && row.SnapshotDate == today);

        Assert.Equal(4, snapshot.Mood);
        Assert.Equal(3, snapshot.Craving);
        Assert.False(snapshot.UsedToday);
        Assert.Equal(1, snapshot.TasksCompleted);
        Assert.NotNull(snapshot.TasksTotal);
        Assert.True(snapshot.TasksTotal >= 1);

        // And GET /progress serves the same day back to the caller.
        var progress = await client.GetFromJsonAsync<ProgressResponse>("/progress?range=7d");
        Assert.NotNull(progress);
        Assert.Contains(progress.Snapshots, day => day.Date == today && day.TasksCompleted == 1);
    }

    private WardlineApiFactory CreateFactory() => new(
        connectionString: postgres.ConnectionString,
        configurationOverrides: new Dictionary<string, string?>
        {
            ["AiService:BaseUrl"] = aiService.BaseUrl,
        });
}
