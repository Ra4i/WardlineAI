using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Safety;

// TASK-024's own rule, aggressively: SOS must show something useful even on
// a dead network, so this never throws and never returns empty. A live
// answer from GET /crisis-resources is preferred when it arrives, but the
// bundled copy below — kept in sync with what TASK-002 seeded — is what the
// SOS screen paints the instant it opens, before that call has even started.
public sealed class CrisisResourcesService(WardlineApiClient api)
{
    public static IReadOnlyList<CrisisResource> BundledFallback { get; } =
    [
        new CrisisResource(
            "bundled-988",
            "988 Suicide & Crisis Lifeline",
            "Free, confidential 24/7 crisis support across the United States.",
            "988",
            "https://988lifeline.org",
            "US"),
        new CrisisResource(
            "bundled-crisis-text-line",
            "Crisis Text Line",
            "24/7 text-based crisis support.",
            "741741",
            "https://www.crisistextline.org",
            "US"),
        new CrisisResource(
            "bundled-samaritans",
            "Samaritans",
            "24/7 confidential emotional support in the UK and Ireland.",
            "116123",
            "https://www.samaritans.org",
            "UK"),
        new CrisisResource(
            "bundled-iasp",
            "International Association for Suicide Prevention",
            "Directory of crisis centres worldwide.",
            null,
            "https://www.iasp.info/resources/Crisis_Centres/",
            "GLOBAL"),
    ];

    // Never throws, and never answers with nothing: an empty or failed
    // response from the server falls back to the bundled copy rather than
    // leaving the SOS screen with an empty list to render.
    public async Task<IReadOnlyList<CrisisResource>> GetAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var resources = await api.Http.GetFromJsonAsync<List<CrisisResource>>(
                "/crisis-resources", cancellationToken);

            return resources is { Count: > 0 } ? resources : BundledFallback;
        }
        catch (Exception)
        {
            return BundledFallback;
        }
    }
}
