namespace WardlineAI.Maui.Services.Guidance;

// One card of guidance text. ActionLabel and ActionRoute are set together or not at all.
public sealed record GuidanceCard(string Title, string Body, string? ActionLabel = null, string? ActionRoute = null);
