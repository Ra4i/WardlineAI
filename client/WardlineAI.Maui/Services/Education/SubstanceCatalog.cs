namespace WardlineAI.Maui.Services.Education;

public sealed record SubstanceSection(string Heading, IReadOnlyList<string> Lines, bool IsList);

// What the A–Z list and the detail page show, without any UI: which items are
// substances, what a search keeps, and which sections an entry has.
public static class SubstanceCatalog
{
    // Keeps the order the server sent, which is the order of the A–Z file.
    public static IReadOnlyList<SubstanceEntry> From(IEnumerable<EducationItem> items) =>
    [
        .. items
            .Select(SubstanceEntry.From)
            .OfType<SubstanceEntry>(),
    ];

    // Matches the title or any other name, ignoring case; a blank query keeps everything.
    public static IReadOnlyList<SubstanceEntry> Search(IReadOnlyList<SubstanceEntry> entries, string? query)
    {
        var text = query?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return entries;
        }

        return
        [
            .. entries.Where(entry =>
                entry.Title.Contains(text, StringComparison.OrdinalIgnoreCase)
                || entry.OtherNames.Any(name => name.Contains(text, StringComparison.OrdinalIgnoreCase))),
        ];
    }

    // The detail page's sections in schema order; a section with nothing to say is left out.
    public static IReadOnlyList<SubstanceSection> Sections(SubstanceEntry entry)
    {
        var candidates = new[]
        {
            Paragraph(SubstanceLabels.WhatItIs, entry.Summary),
            Paragraph(SubstanceLabels.OtherNames, string.Join(", ", Filled(entry.OtherNames))),
            List(SubstanceLabels.Effects, entry.Effects),
            List(SubstanceLabels.LongTermEffects, entry.LongTermEffects),
            Paragraph(SubstanceLabels.Addiction, entry.Addiction),
            List(SubstanceLabels.Risks, entry.Risks),
            List(SubstanceLabels.DangerousCombinations, entry.DangerousCombinations),
            List(SubstanceLabels.EmergencySigns, entry.EmergencySigns),
            List(SubstanceLabels.WarningSigns, entry.WarningSigns),
            List(SubstanceLabels.HowToHelp, entry.HowToHelp),
        };

        return [.. candidates.Where(section => section.Lines.Count > 0)];
    }

    public static bool HasEmergencySigns(SubstanceEntry entry) => Filled(entry.EmergencySigns).Any();

    private static SubstanceSection Paragraph(string heading, string? text) =>
        new(heading, string.IsNullOrWhiteSpace(text) ? [] : [text.Trim()], IsList: false);

    private static SubstanceSection List(string heading, IReadOnlyList<string> lines) =>
        new(heading, [.. Filled(lines)], IsList: true);

    private static IEnumerable<string> Filled(IEnumerable<string> lines) =>
        lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim());
}
