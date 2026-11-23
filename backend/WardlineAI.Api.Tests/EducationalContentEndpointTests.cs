using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class EducationalContentEndpointTests(PostgresFixture fixture)
{
    private static readonly string[] OldSeededSlugs =
    [
        "kakvo-e-triger", "edin-truden-den", "kak-da-reagirash-v-kriza",
        "proveri-znaniyata-si", "ne-sym-sam-v-tova",
    ];

    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    [Fact]
    public async Task The_migrated_database_no_longer_holds_the_old_seeded_items()
    {
        await using var context = fixture.CreateContext();

        Assert.False(await context.EducationalContent.AnyAsync(row => OldSeededSlugs.Contains(row.Slug!)));
    }

    [Theory]
    [InlineData("problem")]
    [InlineData("parent")]
    [InlineData("friend")]
    public async Task No_mode_is_served_any_of_the_old_seeded_items(string mode)
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory, mode);

        var content = await ForModeAsync(client, mode);

        Assert.DoesNotContain(content, item => OldSeededSlugs.Contains(item.Slug!));
    }

    [Fact]
    public async Task Problem_mode_sees_problem_items_and_unrestricted_items_but_not_parent_only_ones()
    {
        var problem = await AddAsync(["problem"]);
        var parent = await AddAsync(["parent"]);
        var everyone = await AddAsync([]);

        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var slugs = (await ForModeAsync(client, "problem")).Select(item => item.Slug).ToHashSet();

        Assert.Contains(problem, slugs);
        Assert.Contains(everyone, slugs);
        Assert.DoesNotContain(parent, slugs);
    }

    [Fact]
    public async Task Parent_mode_sees_parent_items_and_unrestricted_items_but_not_problem_only_ones()
    {
        var problem = await AddAsync(["problem"]);
        var parent = await AddAsync(["parent"]);
        var everyone = await AddAsync([]);

        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var slugs = (await ForModeAsync(client, "parent")).Select(item => item.Slug).ToHashSet();

        Assert.Contains(parent, slugs);
        Assert.Contains(everyone, slugs);
        Assert.DoesNotContain(problem, slugs);
    }

    [Fact]
    public async Task Friend_mode_sees_only_friend_items_and_unrestricted_items()
    {
        var problem = await AddAsync(["problem"]);
        var parentAndFriend = await AddAsync(["parent", "friend"]);
        var everyone = await AddAsync([]);

        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var slugs = (await ForModeAsync(client, "friend")).Select(item => item.Slug).ToHashSet();

        Assert.Contains(parentAndFriend, slugs);
        Assert.Contains(everyone, slugs);
        Assert.DoesNotContain(problem, slugs);
    }

    [Fact]
    public async Task Omitting_mode_falls_back_to_the_callers_own_profile_mode()
    {
        var problem = await AddAsync(["problem"]);
        var parent = await AddAsync(["parent"]);

        using var factory = CreateFactory();
        var client = await SignedInAsync(factory, mode: "parent");

        var content = await client.GetFromJsonAsync<List<EducationalContentResponse>>("/education");
        var slugs = content!.Select(item => item.Slug).ToHashSet();

        Assert.Contains(parent, slugs);
        Assert.DoesNotContain(problem, slugs);
    }

    [Fact]
    public async Task An_account_with_no_mode_chosen_and_no_query_param_sees_nothing()
    {
        using var factory = CreateFactory();
        var client = await SignedInWithNoModeAsync(factory);

        var content = await client.GetFromJsonAsync<List<EducationalContentResponse>>("/education");

        Assert.Empty(content!);
    }

    [Fact]
    public async Task An_unknown_mode_is_refused()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var response = await client.GetAsync("/education?mode=bogus");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unpublished_content_is_never_returned()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        await using (var context = fixture.CreateContext())
        {
            context.EducationalContent.Add(new EducationalContent
            {
                Title = "Draft video",
                Slug = "draft-video-" + Guid.NewGuid(),
                ContentType = EducationalContentType.Video,
                Body = """{"url":"https://example.org/draft.mp4","durationSeconds":60}""",
                TargetModes = ["problem"],
                IsPublished = false,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });

            await context.SaveChangesAsync();
        }

        var content = await ForModeAsync(client, "problem");

        Assert.DoesNotContain(content, item => item.Title == "Draft video");
    }

    [Fact]
    public async Task The_body_comes_back_as_structured_json()
    {
        var slug = await AddAsync(["problem"]);

        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var content = await ForModeAsync(client, "problem");
        var video = content.Single(item => item.Slug == slug);

        Assert.Equal("video", video.ContentType);
        Assert.Equal(
            "https://example.org/videos/triggers.mp4", video.Body.GetProperty("url").GetString());
        Assert.Equal(180, video.Body.GetProperty("durationSeconds").GetInt32());
    }

    [Fact]
    public async Task Educational_content_requires_a_session()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().GetAsync("/education?mode=problem");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // A published video aimed at the given modes, under a slug no other test uses.
    private async Task<string> AddAsync(string[] modes)
    {
        var slug = "endpoint-test-" + Guid.NewGuid();

        await using var context = fixture.CreateContext();
        context.EducationalContent.Add(new EducationalContent
        {
            Title = slug,
            Slug = slug,
            ContentType = EducationalContentType.Video,
            Body = """{"url":"https://example.org/videos/triggers.mp4","durationSeconds":180}""",
            TargetModes = modes,
            IsPublished = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });

        await context.SaveChangesAsync();

        return slug;
    }

    private static async Task<List<EducationalContentResponse>> ForModeAsync(HttpClient client, string mode) =>
        (await client.GetFromJsonAsync<List<EducationalContentResponse>>($"/education?mode={mode}"))!;

    private static async Task<HttpClient> SignedInAsync(WardlineApiFactory factory, string mode = "problem")
    {
        var client = await SignedInWithNoModeAsync(factory);

        var response = await client.PatchAsJsonAsync("/profile/mode", new { mode });
        response.EnsureSuccessStatusCode();

        return client;
    }

    private static async Task<HttpClient> SignedInWithNoModeAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }
}
