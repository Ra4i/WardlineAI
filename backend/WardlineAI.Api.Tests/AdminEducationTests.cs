using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// The CRUD behind /admin/education, the per-type validation in front of it, and
// what the public GET /education does and does not show as a result.
[Collection(nameof(PostgresCollection))]
public class AdminEducationTests(PostgresFixture fixture)
{
    private const string Password = "a-good-enough-password";

    // --- create ------------------------------------------------------------------

    [Fact]
    public async Task An_admin_can_create_a_video_and_read_it_back()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var slug = UniqueSlug();

        var created = await CreateAsync(admin, Video(slug, published: true));

        Assert.Equal("video", created.ContentType);
        Assert.Equal(slug, created.Slug);
        Assert.True(created.IsPublished);
        Assert.False(created.IsReadOnly);
        Assert.Equal("https://example.org/v.mp4", created.Body.GetProperty("url").GetString());
        Assert.Equal(90, created.Body.GetProperty("durationSeconds").GetInt32());

        var fetched = await admin.GetFromJsonAsync<AdminEducationResponse>(
            $"/admin/education/{created.ContentId}");

        Assert.NotNull(fetched);
        Assert.Equal(created.ContentId, fetched.ContentId);
        Assert.Equal(slug, fetched.Slug);
    }

    [Theory]
    [InlineData("story")]
    [InlineData("simulation")]
    [InlineData("quiz")]
    [InlineData("testimonial")]
    public async Task Each_authored_content_type_round_trips(string type)
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var created = await CreateAsync(admin, Payload(type, UniqueSlug(), published: true));

        Assert.Equal(type, created.ContentType);
        Assert.Equal(JsonValueKind.Object, created.Body.ValueKind);

        var fetched = await admin.GetFromJsonAsync<AdminEducationResponse>(
            $"/admin/education/{created.ContentId}");

        Assert.NotNull(fetched);
        Assert.Equal(type, fetched.ContentType);
    }

    [Fact]
    public async Task A_created_item_is_stored_with_the_fields_it_was_given()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var slug = UniqueSlug();

        var created = await CreateAsync(admin, new
        {
            title = "Какво е тригер",
            slug,
            contentType = "testimonial",
            body = new { quote = "Цитат", author = "Автор" },
            targetModes = new[] { "parent" },
            category = "Истории",
            displayOrder = 7,
            isPublished = false,
        });

        await using var context = fixture.CreateContext();
        var row = await context.EducationalContent.SingleAsync(
            content => content.Id == Guid.Parse(created.ContentId));

        Assert.Equal("Какво е тригер", row.Title);
        Assert.Equal(slug, row.Slug);
        Assert.Equal(EducationalContentType.Testimonial, row.ContentType);
        Assert.Equal(["parent"], row.TargetModes);
        Assert.Equal("Истории", row.Category);
        Assert.Equal(7, row.DisplayOrder);
        Assert.False(row.IsPublished);
    }

    [Fact]
    public async Task Creating_without_a_slug_is_allowed_and_stores_null()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var created = await CreateAsync(admin, new
        {
            title = "Без кратко име",
            contentType = "testimonial",
            body = new { quote = "Цитат", author = "Автор" },
            isPublished = true,
        });

        Assert.Null(created.Slug);
    }

    [Fact]
    public async Task A_slug_another_item_already_uses_is_a_409()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var slug = UniqueSlug();

        await CreateAsync(admin, Video(slug, published: true));

        using var again = await admin.PostAsJsonAsync("/admin/education", Video(slug, published: true));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("conflict", await CodeOf(again));
    }

    // --- update ------------------------------------------------------------------

    [Fact]
    public async Task An_admin_can_edit_an_item()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var created = await CreateAsync(admin, Video(UniqueSlug(), published: false));

        using var response = await admin.PutAsJsonAsync(
            $"/admin/education/{created.ContentId}",
            new
            {
                title = "Ново заглавие",
                slug = created.Slug,
                contentType = "video",
                body = new { url = "https://example.org/other.mp4", durationSeconds = 120 },
                targetModes = new[] { "problem", "parent" },
                category = "Практика",
                displayOrder = 3,
                isPublished = true,
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await response.Content.ReadFromJsonAsync<AdminEducationResponse>();

        Assert.NotNull(updated);
        Assert.Equal("Ново заглавие", updated.Title);
        Assert.Equal(120, updated.Body.GetProperty("durationSeconds").GetInt32());
        Assert.Equal(["problem", "parent"], updated.TargetModes);
        Assert.True(updated.IsPublished);
        Assert.Equal(created.ContentId, updated.ContentId);
    }

    [Fact]
    public async Task Editing_something_that_is_not_there_is_a_404()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PutAsJsonAsync(
            $"/admin/education/{Guid.NewGuid()}", Video(UniqueSlug(), published: true));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Keeping_its_own_slug_on_an_edit_is_not_a_conflict_with_itself()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var created = await CreateAsync(admin, Video(UniqueSlug(), published: true));

        using var response = await admin.PutAsJsonAsync(
            $"/admin/education/{created.ContentId}", Video(created.Slug!, published: true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // --- delete ------------------------------------------------------------------

    [Fact]
    public async Task An_admin_can_delete_an_item_and_it_leaves_the_table()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var created = await CreateAsync(admin, Video(UniqueSlug(), published: true));

        using var deleted = await admin.DeleteAsync($"/admin/education/{created.ContentId}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var gone = await admin.GetAsync($"/admin/education/{created.ContentId}");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);

        await using var context = fixture.CreateContext();
        Assert.False(await context.EducationalContent.AnyAsync(
            content => content.Id == Guid.Parse(created.ContentId)));
    }

    [Fact]
    public async Task Deleting_something_that_is_not_there_is_a_404()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.DeleteAsync($"/admin/education/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // --- the list ----------------------------------------------------------------

    [Fact]
    public async Task The_admin_list_includes_unpublished_items()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var draft = await CreateAsync(admin, Video(UniqueSlug(), published: false));

        var listed = await admin.GetFromJsonAsync<List<AdminEducationResponse>>("/admin/education");

        Assert.NotNull(listed);
        Assert.Contains(listed, item => item.ContentId == draft.ContentId && !item.IsPublished);
    }

    // --- the public endpoint -----------------------------------------------------

    [Fact]
    public async Task An_unpublished_item_is_invisible_to_the_public_endpoint()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var draft = await CreateAsync(
            admin, Payload("testimonial", UniqueSlug(), published: false, modes: ["problem"]));

        var visible = await PublicEducationAsync(factory, "problem");

        Assert.DoesNotContain(visible, item => item.ContentId == draft.ContentId);
    }

    [Fact]
    public async Task Publishing_an_item_is_what_makes_it_appear_in_the_app()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var created = await CreateAsync(
            admin, Payload("testimonial", UniqueSlug(), published: false, modes: ["problem"]));

        Assert.DoesNotContain(
            await PublicEducationAsync(factory, "problem"),
            item => item.ContentId == created.ContentId);

        using var published = await admin.PutAsJsonAsync(
            $"/admin/education/{created.ContentId}",
            Payload("testimonial", created.Slug!, published: true, modes: ["problem"]));

        published.EnsureSuccessStatusCode();

        var visible = await PublicEducationAsync(factory, "problem");

        Assert.Contains(visible, item => item.ContentId == created.ContentId);
    }

    [Fact]
    public async Task An_items_target_modes_decide_which_mode_sees_it()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var created = await CreateAsync(
            admin, Payload("testimonial", UniqueSlug(), published: true, modes: ["parent"]));

        Assert.Contains(
            await PublicEducationAsync(factory, "parent"),
            item => item.ContentId == created.ContentId);

        Assert.DoesNotContain(
            await PublicEducationAsync(factory, "problem"),
            item => item.ContentId == created.ContentId);
    }

    // --- validation: unknown fields ----------------------------------------------

    [Fact]
    public async Task An_unknown_field_inside_the_body_is_refused()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Видео",
            contentType = "video",
            body = new { url = "https://example.org/v.mp4", durationSeconds = 90, autoplay = true },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await CodeOf(response));
    }

    [Fact]
    public async Task An_unknown_field_at_the_top_level_is_refused_too()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Видео",
            contentType = "video",
            body = new { url = "https://example.org/v.mp4", durationSeconds = 90 },
            isPublished = true,
            role = "admin",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // --- validation: urls --------------------------------------------------------

    [Theory]
    [InlineData("http://example.org/v.mp4")]
    [InlineData("ftp://example.org/v.mp4")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("//example.org/v.mp4")]
    [InlineData("not-a-url")]
    public async Task A_video_url_that_is_not_https_is_refused(string url)
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Видео",
            contentType = "video",
            body = new { url, durationSeconds = 90 },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var context = fixture.CreateContext();
        Assert.False(await context.EducationalContent.AnyAsync(
            content => content.Title == "Видео" && content.ContentType == EducationalContentType.Video));
    }

    // --- validation: sizes and shapes --------------------------------------------

    [Fact]
    public async Task An_oversized_body_is_refused()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        // Comfortably past MaxBodyBytes once serialized, but well under the
        // request body limit, so this is the body rule talking.
        var paragraph = new string('я', 4000);
        var paragraphs = Enumerable.Repeat(paragraph, 40).ToArray();

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Дълга история",
            contentType = "story",
            body = new { paragraphs },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_single_oversized_paragraph_is_refused_by_its_own_limit()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "История",
            contentType = "story",
            body = new { paragraphs = new[] { new string('я', 4001) } },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_story_with_no_paragraphs_is_refused()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "История",
            contentType = "story",
            body = new { paragraphs = Array.Empty<string>() },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_simulation_step_with_one_choice_is_refused()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Симулация",
            contentType = "simulation",
            body = new { steps = new[] { new { prompt = "Какво правиш?", choices = new[] { "Само едно" } } } },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_quiz_whose_correct_answer_points_past_its_options_is_refused()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Тест",
            contentType = "quiz",
            body = new
            {
                questions = new[]
                {
                    new { prompt = "Кое?", options = new[] { "Едно", "Две" }, correctIndex = 5 },
                },
            },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_body_that_belongs_to_another_content_type_is_refused()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Видео",
            contentType = "video",
            body = new { quote = "Цитат", author = "Автор" },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_missing_title_is_refused(string title)
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title,
            contentType = "testimonial",
            body = new { quote = "Цитат", author = "Автор" },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_content_type_is_refused()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Нещо",
            contentType = "podcast",
            body = new { quote = "Цитат", author = "Автор" },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_target_mode_is_refused()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Нещо",
            contentType = "testimonial",
            body = new { quote = "Цитат", author = "Автор" },
            targetModes = new[] { "teacher" },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Not-Lowercase")]
    [InlineData("has spaces")]
    [InlineData("има кирилица")]
    [InlineData("under_score")]
    public async Task A_slug_outside_the_allowed_characters_is_refused(string slug)
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Нещо",
            slug,
            contentType = "testimonial",
            body = new { quote = "Цитат", author = "Автор" },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // --- the drug A-Z, which the seeder owns -------------------------------------

    // The reason this is refused rather than allowed: SubstanceContentSeeder
    // rewrites every substance row from the bundled file on each startup, so an
    // edit here would be reverted and a creation deleted.
    [Fact]
    public async Task A_substance_item_cannot_be_created_here()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Измислено вещество",
            slug = UniqueSlug(),
            contentType = "substance",
            body = new { summary = "нещо" },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("substances.json", await MessageOf(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_substance_item_is_listed_but_marked_read_only()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        await SeedSubstancesAsync(factory);

        var listed = await admin.GetFromJsonAsync<List<AdminEducationResponse>>("/admin/education");

        Assert.NotNull(listed);

        var substance = listed.FirstOrDefault(item => item.ContentType == "substance");

        Assert.NotNull(substance);
        Assert.True(substance.IsReadOnly);
    }

    [Fact]
    public async Task A_substance_item_cannot_be_edited_or_deleted_here()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        await SeedSubstancesAsync(factory);

        var listed = await admin.GetFromJsonAsync<List<AdminEducationResponse>>("/admin/education");
        var substance = listed!.First(item => item.ContentType == "substance");

        using var edited = await admin.PutAsJsonAsync(
            $"/admin/education/{substance.ContentId}", Video(UniqueSlug(), published: true));

        Assert.Equal(HttpStatusCode.BadRequest, edited.StatusCode);

        using var deleted = await admin.DeleteAsync($"/admin/education/{substance.ContentId}");

        Assert.Equal(HttpStatusCode.BadRequest, deleted.StatusCode);

        await using var context = fixture.CreateContext();
        Assert.True(await context.EducationalContent.AnyAsync(
            content => content.Id == Guid.Parse(substance.ContentId)));
    }

    // A slug the catalog owns would make the startup seeder throw, which would
    // stop the API from starting. Refused at the only point where somebody can
    // still be told why.
    [Fact]
    public async Task A_slug_the_drug_catalog_owns_is_refused_so_the_seeder_cannot_break_startup()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var taken = SubstanceCatalog.Load()[0].Slug;

        using var response = await admin.PostAsJsonAsync("/admin/education", new
        {
            title = "Опит за превземане",
            slug = taken,
            contentType = "testimonial",
            body = new { quote = "Цитат", author = "Автор" },
            isPublished = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("drug A–Z", await MessageOf(response), StringComparison.Ordinal);
    }

    // --- what the stored body looks like -----------------------------------------

    // The stored body is the re-serialized DTO, not the bytes that arrived, so
    // nothing the DTO does not name can reach the database or the client.
    [Fact]
    public async Task The_stored_body_holds_only_the_fields_the_type_declares()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);

        var created = await CreateAsync(admin, new
        {
            title = "Свидетелство",
            contentType = "testimonial",
            body = new { quote = "  Цитат с празни места  ", author = "Автор" },
            isPublished = true,
        });

        await using var context = fixture.CreateContext();
        var row = await context.EducationalContent.SingleAsync(
            content => content.Id == Guid.Parse(created.ContentId));

        using var document = JsonDocument.Parse(row.Body);

        Assert.Equal(
            ["quote", "author"],
            document.RootElement.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)
                .OrderBy(name => name == "quote" ? 0 : 1));

        // And it was trimmed on the way in.
        Assert.Equal("Цитат с празни места", document.RootElement.GetProperty("quote").GetString());
    }

    // --- helpers -----------------------------------------------------------------

    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    private static string UniqueSlug() => "s" + Guid.NewGuid().ToString("N")[..12];

    private static object Video(string slug, bool published) => new
    {
        title = "Видео",
        slug,
        contentType = "video",
        body = new { url = "https://example.org/v.mp4", durationSeconds = 90 },
        isPublished = published,
    };

    private static object Payload(
        string type, string slug, bool published, string[]? modes = null) => type switch
    {
        "video" => new
        {
            title = "Видео",
            slug,
            contentType = type,
            body = (object)new { url = "https://example.org/v.mp4", durationSeconds = 90 },
            targetModes = modes ?? [],
            isPublished = published,
        },
        "story" => new
        {
            title = "История",
            slug,
            contentType = type,
            body = (object)new { paragraphs = new[] { "Първи абзац.", "Втори абзац." } },
            targetModes = modes ?? [],
            isPublished = published,
        },
        "simulation" => new
        {
            title = "Симулация",
            slug,
            contentType = type,
            body = (object)new
            {
                steps = new[]
                {
                    new { prompt = "Какво правиш?", choices = new[] { "Изслушвам", "Настоявам" } },
                },
            },
            targetModes = modes ?? [],
            isPublished = published,
        },
        "quiz" => new
        {
            title = "Тест",
            slug,
            contentType = type,
            body = (object)new
            {
                questions = new[]
                {
                    new { prompt = "Кое е първо?", options = new[] { "Изслушване", "Игнориране" }, correctIndex = 0 },
                },
            },
            targetModes = modes ?? [],
            isPublished = published,
        },
        _ => new
        {
            title = "Свидетелство",
            slug,
            contentType = "testimonial",
            body = (object)new { quote = "Цитат", author = "Автор" },
            targetModes = modes ?? [],
            isPublished = published,
        },
    };

    private static async Task<AdminEducationResponse> CreateAsync(HttpClient admin, object payload)
    {
        using var response = await admin.PostAsJsonAsync("/admin/education", payload);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<AdminEducationResponse>())!;
    }

    private static async Task<string?> CodeOf(HttpResponseMessage response)
    {
        var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return document.RootElement.GetProperty("error").GetProperty("code").GetString();
    }

    private static async Task<string> MessageOf(HttpResponseMessage response)
    {
        var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return document.RootElement.GetProperty("error").GetProperty("message").GetString() ?? string.Empty;
    }

    private static async Task<List<EducationalContentResponse>> PublicEducationAsync(
        WardlineApiFactory factory, string mode)
    {
        var session = await factory.CreateClient().PostAsync("/session", null);
        session.EnsureSuccessStatusCode();

        var token = (await session.Content.ReadFromJsonAsync<SessionResponse>())!.SessionToken;

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return (await client.GetFromJsonAsync<List<EducationalContentResponse>>($"/education?mode={mode}"))!;
    }

    // The drug A-Z, put in place by the real seeder. The API does this at
    // startup, but only when Database:AutoMigrate is on, and the Test settings
    // turn it off -- so a test that needs substance rows asks for them.
    private static async Task SeedSubstancesAsync(WardlineApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();

        await scope.ServiceProvider.GetRequiredService<SubstanceContentSeeder>().SeedAsync();
    }

    // An admin account, seeded the way production does, then logged in so the
    // token carries the role claim.
    private async Task<HttpClient> AdminClientAsync(WardlineApiFactory factory)
    {
        var username = "ad" + Guid.NewGuid().ToString("N")[..10];

        using (var scope = factory.Services.CreateScope())
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [AdminAccountSeeder.UsernameVariable] = username,
                    [AdminAccountSeeder.PasswordVariable] = Password,
                })
                .Build();

            await scope.ServiceProvider.GetRequiredService<AdminAccountSeeder>().SeedAsync(configuration);
        }

        var login = await factory.CreateClient()
            .PostAsJsonAsync("/auth/login", new CredentialsRequest(username, Password));

        login.EnsureSuccessStatusCode();

        var session = (await login.Content.ReadFromJsonAsync<SessionResponse>())!;

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.SessionToken);

        return client;
    }
}
