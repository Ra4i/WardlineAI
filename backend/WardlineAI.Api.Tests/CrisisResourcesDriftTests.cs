using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Safety;
using ClientCrisisResourcesService = WardlineAI.Maui.Services.Safety.CrisisResourcesService;

namespace WardlineAI.Api.Tests;

// The SOS screen shows the client's bundled list when the API is unreachable,
// and the seeded rows otherwise. Only the phone numbers are compared: they are
// what a person dials, and the wording is allowed to differ.
public class CrisisResourcesDriftTests
{
    [Fact]
    public void The_bundled_client_fallback_offers_the_same_numbers_as_the_active_seed()
    {
        var bundled = ClientCrisisResourcesService.BundledFallback
            .Select(resource => resource.PhoneNumber)
            .OfType<string>()
            .Order(StringComparer.Ordinal)
            .ToList();

        var seeded = ActiveSeededNumbers().Order(StringComparer.Ordinal).ToList();

        Assert.NotEmpty(seeded);
        Assert.Equal(seeded, bundled);
    }

    [Fact]
    public void Every_seeded_resource_that_is_not_served_is_outside_bulgaria()
    {
        var inactive = SeedRows().Where(row => !IsActive(row));

        Assert.All(inactive, row => Assert.NotEqual("BG", row[nameof(CrisisResource.Region)]));
    }

    private static IEnumerable<string> ActiveSeededNumbers() =>
        SeedRows()
            .Where(IsActive)
            .Select(row => row.TryGetValue(nameof(CrisisResource.PhoneNumber), out var number) ? number as string : null)
            .OfType<string>()
            .ToList();

    private static bool IsActive(IDictionary<string, object?> row) =>
        row.TryGetValue(nameof(CrisisResource.IsActive), out var active) && active is true;

    private static List<IDictionary<string, object?>> SeedRows()
    {
        // Seed data is only kept in the design-time model; building it needs no database connection.
        var options = new DbContextOptionsBuilder<WardlineDbContext>()
            .UseNpgsql("Host=unused")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var context = new WardlineDbContext(options);

        return [.. context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(CrisisResource))!.GetSeedData()];
    }
}
