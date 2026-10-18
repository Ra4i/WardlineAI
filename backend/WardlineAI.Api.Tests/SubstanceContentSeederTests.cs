using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class SubstanceContentSeederTests(PostgresFixture fixture)
{
    private const int EntryCount = 31;

    // App-authored copy that is about alcohol or tobacco. The A–Z itself may
    // still warn about mixing drugs with alcohol, so substance rows are not checked.
    private static readonly string[] DroppedTopics = ["алкохол", "никотин", "тютюн", "цигар"];

    [Fact]
    public async Task Seeding_twice_leaves_one_row_per_entry_and_changes_nothing_the_second_time()
    {
        await SeedAsync();
        var second = await SeedAsync();

        Assert.Equal(new SubstanceSeedResult(0, 0, 0), second);

        await using var context = fixture.CreateContext();
        var slugs = await context.EducationalContent
            .Where(row => row.ContentType == EducationalContentType.Substance)
            .Select(row => row.Slug)
            .ToListAsync();

        Assert.Equal(EntryCount, slugs.Count);
        Assert.Equal(slugs.Count, slugs.Distinct().Count());
    }

    [Fact]
    public async Task Rows_follow_the_file_order_with_every_mode_allowed()
    {
        await SeedAsync();

        await using var context = fixture.CreateContext();
        var rows = await context.EducationalContent
            .Where(row => row.ContentType == EducationalContentType.Substance)
            .OrderBy(row => row.DisplayOrder)
            .ToListAsync();

        Assert.Equal(SubstanceCatalog.Load().Select(entry => entry.Slug), rows.Select(row => row.Slug));
        Assert.All(rows, row =>
        {
            Assert.Empty(row.TargetModes);
            Assert.True(row.IsPublished);
            Assert.Equal(SubstanceCatalog.Category, row.Category);
        });
    }

    [Fact]
    public async Task An_edited_entry_is_rewritten_and_one_taken_out_of_the_file_is_removed()
    {
        await SeedAsync();

        var entries = SubstanceCatalog.Load();
        var edited = entries.Take(entries.Count - 1)
            .Select((entry, index) => index == 0 ? entry with { Summary = entry.Summary + " Редактирано." } : entry)
            .ToList();

        await using (var context = fixture.CreateContext())
        {
            var result = await new SubstanceContentSeeder(context, TimeProvider.System).SeedAsync(edited);

            Assert.Equal(new SubstanceSeedResult(0, 1, 1), result);
        }

        var dropped = entries[^1].Slug;

        await using (var check = fixture.CreateContext())
        {
            Assert.False(await check.EducationalContent.AnyAsync(row => row.Slug == dropped));
        }

        // Put the shipped file back for the other tests in the collection.
        Assert.Equal(new SubstanceSeedResult(1, 1, 0), await SeedAsync());
    }

    [Fact]
    public async Task Every_mode_sees_the_whole_drug_a_to_z()
    {
        await SeedAsync();

        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        foreach (var mode in new[] { "problem", "parent", "friend" })
        {
            var client = await SignedInAsync(factory, mode);
            var content = await client.GetFromJsonAsync<List<EducationalContentResponse>>($"/education?mode={mode}");
            var substances = content!.Where(item => item.ContentType == "substance").ToList();

            Assert.Equal(EntryCount, substances.Count);
            Assert.Equal(SubstanceCatalog.Load().Select(entry => entry.Slug), substances.Select(item => item.Slug));
            Assert.All(substances, item => Assert.Equal(item.Slug, item.Body.GetProperty("slug").GetString()));
        }
    }

    [Fact]
    public async Task After_migrating_and_seeding_no_app_authored_copy_is_about_alcohol_or_tobacco()
    {
        await SeedAsync();

        await using var context = fixture.CreateContext();

        var questions = await context.RiskAssessmentQuestions.ToListAsync();
        var texts = questions.Select(question => question.Prompt)
            .Concat(questions.SelectMany(question => question.Options.Select(option => option.Label)))
            .Concat(await context.EducationalContent
                .Where(row => row.ContentType != EducationalContentType.Substance)
                .Select(row => row.Title + " " + row.Body)
                .ToListAsync())
            .Concat(await context.Badges.Select(badge => badge.Name + " " + badge.Description).ToListAsync())
            .Concat(await context.ChallengeTemplates.Select(template => template.Title + " " + template.Description).ToListAsync())
            .Concat(await context.CrisisResources.Select(resource => resource.Name + " " + resource.Description).ToListAsync())
            .ToList();

        Assert.NotEmpty(texts);
        Assert.All(texts, text =>
            Assert.DoesNotContain(DroppedTopics, topic => text.Contains(topic, StringComparison.OrdinalIgnoreCase)));

        Assert.False(await context.EducationalContent.AnyAsync(row => row.Slug == "alkohol" || row.Slug == "nikotin"));
    }

    private async Task<SubstanceSeedResult> SeedAsync()
    {
        await using var context = fixture.CreateContext();

        return await new SubstanceContentSeeder(context, TimeProvider.System).SeedAsync();
    }

    private static async Task<HttpClient> SignedInAsync(WardlineApiFactory factory, string mode)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        var chosen = await client.PatchAsJsonAsync("/profile/mode", new { mode });
        chosen.EnsureSuccessStatusCode();

        return client;
    }
}
