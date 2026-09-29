namespace WardlineAI.Maui.Services.Guidance;

// What the Guidance screen says — the same arrangement as GamificationPanel,
// and for the same reason: which sentence someone sees is logic, not
// layout, and belongs somewhere a test can reach without a device. Free of
// Microsoft.Maui types so the test project links it in directly.
public sealed class GuidancePanel
{
    public string? Message { get; private set; } = GuidanceLabels.EmptyState;
}
