using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace WardlineAI.Api.Tests;

// TASK-029's own verification line: seeded content of each type renders
// correctly per mode filter. What a client viewer does with a body is its
// own concern — this is everything the backend owns: which rows a mode sees,
// that an unrestricted row (an empty TargetModes list) reaches every mode,
// that an unpublished row reaches none, and that the body comes back as
// valid JSON rather than a double-encoded string.
[Collection(nameof(PostgresCollection))]
public class EducationalContentEndpointTests(PostgresFixture fixture)
{
    // Seeded in this task — see SeedData. video+story are problem-only,
    // simulation is problem+parent, quiz is unrestricted, testimonial is
    // parent+friend.
    private const string VideoSlug = "kakvo-e-triger";
    private const string StorySlug = "edin-truden-den";
    private const string SimulationSlug = "kak-da-reagirash-v-kriza";
    private const string QuizSlug = "proveri-znaniyata-si";
    private const string TestimonialSlug = "ne-sym-sam-v-tova";

    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    [Fact]
    public async Task Problem_mode_sees_its_own_content_and_the_unrestricted_quiz()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var content = await ForModeAsync(client, "problem");
        var slugs = content.Select(item => item.Slug).ToHashSet();

        Assert.Contains(VideoSlug, slugs);
        Assert.Contains(StorySlug, slugs);
        Assert.Contains(SimulationSlug, slugs);
        Assert.Contains(QuizSlug, slugs);
        Assert.DoesNotContain(TestimonialSlug, slugs);
    }

    [Fact]
    public async Task Parent_mode_sees_the_simulation_testimonial_and_quiz_but_not_the_problem_only_items()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var content = await ForModeAsync(client, "parent");
        var slugs = content.Select(item => item.Slug).ToHashSet();

        Assert.Contains(SimulationSlug, slugs);
        Assert.Contains(TestimonialSlug, slugs);
        Assert.Contains(QuizSlug, slugs);
        Assert.DoesNotContain(VideoSlug, slugs);
        Assert.DoesNotContain(StorySlug, slugs);
    }

    [Fact]
    public async Task Friend_mode_sees_only_the_testimonial_and_the_unrestricted_quiz()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var content = await ForModeAsync(client, "friend");
        var slugs = content.Select(item => item.Slug).ToHashSet();

        Assert.Contains(TestimonialSlug, slugs);
        Assert.Contains(QuizSlug, slugs);
        Assert.DoesNotContain(VideoSlug, slugs);
        Assert.DoesNotContain(StorySlug, slugs);
        Assert.DoesNotContain(SimulationSlug, slugs);
    }

    [Fact]
    public async Task Omitting_mode_falls_back_to_the_callers_own_profile_mode()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory, mode: "parent");

        var content = await client.GetFromJsonAsync<List<EducationalContentResponse>>("/education");
        var slugs = content!.Select(item => item.Slug).ToHashSet();

        Assert.Contains(TestimonialSlug, slugs);
        Assert.DoesNotContain(VideoSlug, slugs);
    }

    // An account that has not chosen a mode yet, and supplies none, has
    // nothing to filter by — an empty library rather than a guess at what
    // it should show.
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

    // The body comes back as real, nested JSON — not a JSON string
    // containing escaped JSON — so the client can read it with an ordinary
    // deserializer for whichever shape its ContentType implies.
    [Fact]
    public async Task The_body_comes_back_as_structured_json_matching_the_seeded_shape()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var content = await ForModeAsync(client, "problem");
        var video = content.Single(item => item.Slug == VideoSlug);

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

    // ---- Helpers ------------------------------------------------------------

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
