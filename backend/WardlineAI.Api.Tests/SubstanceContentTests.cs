using System.Text.Json;
using System.Text.RegularExpressions;

namespace WardlineAI.Api.Tests;

// The drug A–Z as shipped: Data/Education/substances.json, copied next to the
// test assembly and read from disk, so a broken file fails here before any seeding.
public class SubstanceContentTests
{
    private const string SourcePrefix = "https://www.drugsinfo-bg.org/azbuka-na-narkoticite/";

    private const int MaxBullets = 6;

    private static readonly string[] Slugs =
    [
        "obshto-za-narkotitsite", "amfetamini-i-metamfetamini", "anabolni-steroidi", "ayahuaska",
        "ghb-gbl-1-4-bd", "dmt", "dxm", "drugi-veshtestva", "ekstazi", "zopiklon", "ibogain", "inhalanti",
        "kanabis", "kokain", "kofein", "kratom", "lsd", "magicheski-gabi", "metadon", "mefedron",
        "novi-psihoaktivni-veshtestva", "opiati-i-opioidi", "pejot", "pcp", "poppers", "salviya",
        "sintetichni-kanabinoidi", "sintetichni-katinoni", "sanotvorni-i-trankvilanti", "havajska-roza", "heroin",
    ];

    private static readonly string[] Categories =
        ["stimulant", "depressant", "hallucinogen", "dissociative", "opioid", "cannabinoid", "other", "general"];

    // A number followed by a unit is a dose or a quantity; the A–Z never gives one.
    private static readonly Regex DoseOrQuantity =
        new(@"\d+\s*(мг|mg|мкг|mcg|µg|мл|ml|грам)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [Fact]
    public void The_file_holds_exactly_the_31_specified_entries_in_order()
    {
        Assert.Equal(Slugs, Shipped().Select(entry => entry.Slug));
    }

    [Fact]
    public void Every_slug_is_unique()
    {
        var slugs = Shipped().Select(entry => entry.Slug).ToList();

        Assert.Equal(slugs.Count, slugs.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData("alkohol")]
    [InlineData("nikotin")]
    public void Alcohol_and_nicotine_have_no_entry(string slug)
    {
        Assert.DoesNotContain(Shipped(), entry => entry.Slug == slug);
    }

    [Fact]
    public void Every_entry_has_a_slug_title_known_category_summary_and_source()
    {
        Assert.All(Shipped(), entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Slug));
            Assert.False(string.IsNullOrWhiteSpace(entry.Title), entry.Slug);
            Assert.Contains(entry.Category, Categories);
            Assert.False(string.IsNullOrWhiteSpace(entry.Summary), entry.Slug);
            Assert.False(string.IsNullOrWhiteSpace(entry.SourceUrl), entry.Slug);
        });
    }

    [Fact]
    public void Every_substance_entry_has_effects_and_risks()
    {
        Assert.All(Shipped().Where(entry => entry.Category != "general"), entry =>
        {
            Assert.True(entry.Effects.Any(line => !string.IsNullOrWhiteSpace(line)), $"{entry.Slug} has no effects.");
            Assert.True(entry.Risks.Any(line => !string.IsNullOrWhiteSpace(line)), $"{entry.Slug} has no risks.");
        });
    }

    [Fact]
    public void Every_source_points_at_its_own_page_on_drugsinfo_bg()
    {
        Assert.All(Shipped(), entry => Assert.StartsWith(SourcePrefix + entry.Slug, entry.SourceUrl, StringComparison.Ordinal));
    }

    [Fact]
    public void No_text_names_a_dose_or_a_quantity()
    {
        Assert.All(Shipped(), entry =>
            Assert.All(Texts(entry), text => Assert.DoesNotMatch(DoseOrQuantity, text)));
    }

    [Fact]
    public void No_list_has_a_blank_line()
    {
        Assert.All(Shipped(), entry =>
            Assert.All(Lists(entry), list =>
                Assert.All(list, line => Assert.False(string.IsNullOrWhiteSpace(line), entry.Slug))));
    }

    // Other names are shown as one line; every other list is a section of bullets.
    [Fact]
    public void No_section_has_more_than_six_bullets()
    {
        Assert.All(Shipped(), entry =>
            Assert.All(Lists(entry).Skip(1), list =>
                Assert.True(list.Count <= MaxBullets, $"{entry.Slug} has a section of {list.Count} bullets.")));
    }

    [Fact]
    public void The_embedded_copy_the_seeder_reads_is_the_file_on_disk()
    {
        Assert.Equal(Shipped(), SubstanceCatalog.Load(), new EntryComparer());
    }

    private static IReadOnlyList<SubstanceEntry> Shipped()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "substances.json");

        return JsonSerializer.Deserialize<List<SubstanceEntry>>(
            File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }

    private static IEnumerable<IReadOnlyList<string>> Lists(SubstanceEntry entry) =>
    [
        entry.OtherNames, entry.Effects, entry.LongTermEffects, entry.Risks, entry.DangerousCombinations,
        entry.EmergencySigns, entry.WarningSigns, entry.HowToHelp,
    ];

    private static IEnumerable<string> Texts(SubstanceEntry entry) =>
        new[] { entry.Slug, entry.Title, entry.Category, entry.Summary, entry.Addiction, entry.SourceUrl }
            .Concat(Lists(entry).SelectMany(list => list));

    private sealed class EntryComparer : IEqualityComparer<SubstanceEntry>
    {
        public bool Equals(SubstanceEntry? x, SubstanceEntry? y) =>
            x is not null && y is not null && SubstanceCatalog.ToJson(x) == SubstanceCatalog.ToJson(y);

        public int GetHashCode(SubstanceEntry obj) => SubstanceCatalog.ToJson(obj).GetHashCode(StringComparison.Ordinal);
    }
}
