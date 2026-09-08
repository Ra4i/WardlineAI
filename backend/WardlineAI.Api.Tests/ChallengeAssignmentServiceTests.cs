using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// The nightly sweep and its on-demand fallback, driven directly — the same
// arrangement ProgressRollupTests uses for ProgressRollupService, so a test
// can assign a specific day without moving the clock.
[Collection(nameof(PostgresCollection))]
public class ChallengeAssignmentServiceTests(PostgresFixture fixture)
{
    // The sweep is global — it assigns every active user in the database, and
    // WardlineApiFactory's Postgres container is shared across every test in
    // this collection, so the returned count includes accounts other tests
    // created too. What this test can assert is this account's own row.
    [Fact]
    public async Task Sweeping_a_day_assigns_this_user_at_least_one_challenge()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await AssignDayAsync(factory, Today());

        await using var context = fixture.CreateContext();

        var assigned = await context.DailyChallengeAssignments
            .Where(assignment => assignment.UserId == userId && assignment.AssignedDate == Today())
            .CountAsync();

        Assert.InRange(assigned, 1, ChallengeAssignmentService.ChallengesPerDay);
    }

    // Idempotent: a second sweep of the same day must not add to what the
    // first one wrote — the same rule ProgressRollupService's own idempotency
    // test follows for snapshots.
    [Fact]
    public async Task Sweeping_the_same_day_twice_does_not_duplicate_assignments()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await AssignDayAsync(factory, Today());
        await AssignDayAsync(factory, Today());

        await using var context = fixture.CreateContext();

        var rows = await context.DailyChallengeAssignments
            .Where(assignment => assignment.UserId == userId && assignment.AssignedDate == Today())
            .ToListAsync();

        var distinctTemplates = rows.Select(row => row.ChallengeTemplateId).Distinct().Count();

        Assert.Equal(rows.Count, distinctTemplates);
    }

    // A soft-deleted user is not owed a fresh set of challenges — the same
    // "no identity to keep serving" rule every other nightly sweep follows
    // for a deleted account.
    [Fact]
    public async Task A_deleted_user_is_not_assigned_challenges()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await using (var context = fixture.CreateContext())
        {
            var user = await context.Users.SingleAsync(u => u.Id == userId);
            user.DeletedAt = DateTimeOffset.UtcNow;
            await context.SaveChangesAsync();
        }

        await AssignDayAsync(factory, Today());

        await using var verify = fixture.CreateContext();

        Assert.False(await verify.DailyChallengeAssignments
            .AnyAsync(assignment => assignment.UserId == userId && assignment.AssignedDate == Today()));
    }

    // TASK-027's own fallback rule: if the library has no active templates
    // when a day is assigned, reusing yesterday's exact set beats an empty
    // card.
    //
    // Disabling every template reaches across the whole shared database —
    // this collection's Postgres container has no per-test isolation, see
    // WardlineApiFactory — so the change is always undone in a finally,
    // whether the assertions pass or fail, rather than leaking into whatever
    // test runs next.
    [Fact]
    public async Task With_no_active_templates_the_fallback_reuses_yesterdays_set()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        var yesterday = Today().AddDays(-1);
        var reusedTemplateId = Guid.Parse("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c01");

        await using (var context = fixture.CreateContext())
        {
            context.DailyChallengeAssignments.Add(new DailyChallengeAssignment
            {
                UserId = userId,
                ChallengeTemplateId = reusedTemplateId,
                AssignedDate = yesterday,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });

            await context.SaveChangesAsync();
        }

        await using (var context = fixture.CreateContext())
        {
            // Empties the library entirely, the edge case the fallback
            // exists for.
            await context.ChallengeTemplates.ExecuteUpdateAsync(
                setters => setters.SetProperty(template => template.IsActive, false));
        }

        try
        {
            using var scope = factory.Services.CreateScope();
            var assignment = scope.ServiceProvider.GetRequiredService<ChallengeAssignmentService>();
            var today = await assignment.EnsureAssignedAsync(userId, Today());

            Assert.Single(today);
            Assert.Equal(reusedTemplateId, today[0].ChallengeTemplateId);
        }
        finally
        {
            await using var context = fixture.CreateContext();

            await context.ChallengeTemplates.ExecuteUpdateAsync(
                setters => setters.SetProperty(template => template.IsActive, true));
        }
    }

    // ---- Helpers ------------------------------------------------------------

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    private static async Task<int> AssignDayAsync(WardlineApiFactory factory, DateOnly day)
    {
        using var scope = factory.Services.CreateScope();

        return await scope.ServiceProvider
            .GetRequiredService<ChallengeAssignmentService>()
            .AssignDayAsync(day);
    }

    private static async Task<Guid> UserIdAsync(HttpClient client)
    {
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return Guid.Parse(profile!.UserId);
    }

    private static async Task<HttpClient> SignedInAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", session!.SessionToken);

        var mode = await client.PatchAsJsonAsync("/profile/mode", new { mode = UserModes.Problem });
        mode.EnsureSuccessStatusCode();

        return client;
    }
}
