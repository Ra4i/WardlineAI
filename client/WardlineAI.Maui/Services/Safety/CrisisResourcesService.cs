using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Safety;

public sealed class CrisisResourcesService(WardlineApiClient api)
{
    public const string EmergencyNumber = "112";

    // Mirrors the active rows of the backend seed (SeedData.cs); a backend test
    // fails when the two sets of phone numbers differ.
    public static IReadOnlyList<CrisisResource> BundledFallback { get; } =
    [
        new CrisisResource(
            "bundled-112",
            "112 — Единен европейски номер за спешни повиквания",
            "Безплатен, денонощен номер за спешна помощ в България и навсякъде в ЕС.",
            EmergencyNumber,
            null,
            "BG"),
    ];

    // The emergency number first, then Bulgarian resources, then the rest;
    // OrderBy is stable, so each group keeps its order.
    public static IReadOnlyList<CrisisResource> Ordered(IEnumerable<CrisisResource> resources) =>
    [
        .. resources.OrderBy(resource =>
            resource.PhoneNumber == EmergencyNumber ? 0 : resource.Region == "BG" ? 1 : 2),
    ];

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
