using System.Net;
using System.Text;
using System.Text.Json;

namespace WardlineAI.Maui.Tests;

public class SubstanceCatalogTests
{
    private static readonly SubstanceEntry Cannabis = new()
    {
        Slug = "kanabis",
        Title = "Канабис",
        OtherNames = ["марихуана", "хашиш"],
        Category = "cannabinoid",
        Summary = "Обобщение.",
        Effects = ["Отпускане."],
        Risks = ["Тревожност."],
        EmergencySigns = ["Паническа атака."],
        SourceUrl = "https://www.drugsinfo-bg.org/azbuka-na-narkoticite/kanabis/",
    };

    private static readonly SubstanceEntry Amphetamines = new()
    {
        Slug = "amfetamini-i-metamfetamini",
        Title = "Амфетамини и метамфетамини",
        OtherNames = ["спийд", "пико"],
        Category = "stimulant",
        Summary = "Обобщение.",
        SourceUrl = "https://www.drugsinfo-bg.org/azbuka-na-narkoticite/amfetamini-i-metamfetamini/",
    };

    private static readonly IReadOnlyList<SubstanceEntry> Both = [Cannabis, Amphetamines];

    [Fact]
    public void Only_substance_items_become_entries_and_the_server_order_is_kept()
    {
        var items = new[]
        {
            Item("story", """{"paragraphs":["x"]}"""),
            Item("substance", JsonSerializer.Serialize(Amphetamines, Web)),
            Item("substance", """{"title":"Без slug"}"""),
            Item("substance", JsonSerializer.Serialize(Cannabis, Web)),
        };

        Assert.Equal(["amfetamini-i-metamfetamini", "kanabis"], SubstanceCatalog.From(items).Select(entry => entry.Slug));
    }

    [Fact]
    public void A_body_with_explicit_nulls_reads_as_empty_lists_and_text()
    {
        var entry = SubstanceEntry.From(Item(
            "substance", """{"slug":"x","title":"X","otherNames":null,"effects":null,"addiction":null}"""));

        Assert.NotNull(entry);
        Assert.Empty(entry.OtherNames);
        Assert.Empty(entry.Effects);
        Assert.Equal(string.Empty, entry.Addiction);
    }

    [Fact]
    public void A_blank_search_keeps_every_entry_in_order()
    {
        Assert.Equal(Both, SubstanceCatalog.Search(Both, "   "));
        Assert.Equal(Both, SubstanceCatalog.Search(Both, null));
    }

    [Theory]
    [InlineData("канаб", "kanabis")]
    [InlineData("КАНАБИС", "kanabis")]
    [InlineData("  амфет ", "amfetamini-i-metamfetamini")]
    public void Search_matches_the_title_ignoring_case(string query, string slug)
    {
        Assert.Equal([slug], SubstanceCatalog.Search(Both, query).Select(entry => entry.Slug));
    }

    [Theory]
    [InlineData("Спийд", "amfetamini-i-metamfetamini")]
    [InlineData("хаш", "kanabis")]
    public void Search_matches_other_names_ignoring_case(string query, string slug)
    {
        Assert.Equal([slug], SubstanceCatalog.Search(Both, query).Select(entry => entry.Slug));
    }

    [Fact]
    public void A_search_with_no_match_is_empty()
    {
        Assert.Empty(SubstanceCatalog.Search(Both, "кофеин"));
    }

    [Fact]
    public void Sections_come_in_schema_order_and_empty_ones_are_left_out()
    {
        var full = Cannabis with
        {
            LongTermEffects = ["a"],
            Addiction = "b",
            DangerousCombinations = ["c"],
            WarningSigns = ["d"],
            HowToHelp = ["e"],
        };

        Assert.Equal(
            [
                "Какво е", "Други имена", "Ефекти", "Дългосрочни ефекти", "Зависимост", "Рискове",
                "Опасни комбинации", "Спешни признаци", "Как да разпознаем употреба", "Как да помогнем",
            ],
            SubstanceCatalog.Sections(full).Select(section => section.Heading));

        Assert.Equal(
            ["Какво е", "Други имена", "Ефекти", "Рискове", "Спешни признаци"],
            SubstanceCatalog.Sections(Cannabis).Select(section => section.Heading));
    }

    [Fact]
    public void Blank_lines_do_not_make_a_section_and_other_names_read_as_one_line()
    {
        var entry = Amphetamines with { Effects = ["", "  "], Addiction = " " };
        var sections = SubstanceCatalog.Sections(entry);

        Assert.DoesNotContain(sections, section => section.Heading is "Ефекти" or "Зависимост");
        Assert.Equal(["спийд, пико"], sections.Single(section => section.Heading == "Други имена").Lines);
    }

    [Fact]
    public void Only_an_entry_with_emergency_signs_gets_the_emergency_block()
    {
        Assert.True(SubstanceCatalog.HasEmergencySigns(Cannabis));
        Assert.False(SubstanceCatalog.HasEmergencySigns(Amphetamines));
        Assert.False(SubstanceCatalog.HasEmergencySigns(Amphetamines with { EmergencySigns = [" "] }));
    }

    [Theory]
    [InlineData("stimulant", "Стимулант")]
    [InlineData("depressant", "Депресант")]
    [InlineData("hallucinogen", "Халюциноген")]
    [InlineData("dissociative", "Дисоциатив")]
    [InlineData("opioid", "Опиоид")]
    [InlineData("cannabinoid", "Канабиноид")]
    [InlineData("other", "Друго")]
    [InlineData("general", "Общо")]
    [InlineData("unknown", "Друго")]
    public void Every_category_key_has_a_bulgarian_chip(string category, string label)
    {
        Assert.Equal(label, SubstanceLabels.CategoryLabel(category));
    }

    [Fact]
    public void The_detail_route_carries_the_escaped_slug_and_is_a_known_route()
    {
        var route = AppRoutes.SubstanceFor("ghb-gbl-1-4-bd");

        Assert.Equal("substance?slug=ghb-gbl-1-4-bd", route);
        Assert.True(AppRoutes.IsKnown(route));
        Assert.Contains(AppRoutes.Substance, AppRoutes.Detail);
        Assert.Equal("substance?slug=a%20b", AppRoutes.SubstanceFor("a b"));
    }

    [Fact]
    public async Task The_directory_answers_from_what_the_list_loaded_without_a_request()
    {
        var handler = new CountingHandler("[]");
        var directory = new SubstanceDirectory(Service(handler));

        directory.Remember(Both);

        Assert.Equal(Cannabis, await directory.FindAsync("kanabis"));
        Assert.Equal(0, handler.Requests);
    }

    [Fact]
    public async Task An_unknown_slug_is_looked_up_once_for_the_callers_own_mode()
    {
        var body = $$"""
            [{"contentId":"1","title":"Канабис","slug":"kanabis","contentType":"substance","category":"Азбука на наркотиците",
              "body":{{JsonSerializer.Serialize(Cannabis, Web)}}}]
            """;
        var handler = new CountingHandler(body);
        var directory = new SubstanceDirectory(Service(handler));

        Assert.Equal("Канабис", (await directory.FindAsync("kanabis"))?.Title);
        Assert.Null(await directory.FindAsync("nyama-takova"));
        Assert.Equal("/education", handler.LastPath);
        Assert.Equal(2, handler.Requests);
    }

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static EducationItem Item(string type, string body) =>
        new(Guid.NewGuid().ToString(), "t", null, type, JsonDocument.Parse(body).RootElement.Clone(), null);

    private static EducationService Service(HttpMessageHandler handler) =>
        new(new WardlineApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://api.test") }));

    private sealed class CountingHandler(string json) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        public string? LastPath { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            LastPath = request.RequestUri?.PathAndQuery;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }
    }
}
