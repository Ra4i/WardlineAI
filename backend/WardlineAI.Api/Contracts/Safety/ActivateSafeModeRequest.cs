namespace WardlineAI.Api.Contracts.Safety;

// At least one trusted contact is required: Safe Mode with nobody designated
// to watch it is not opt-in location sharing, it is a location logger with no
// reader — see SafeModeController.Activate.
public sealed record ActivateSafeModeRequest(
    List<string>? TrustedContactIds,
    int? InactivityThresholdMinutes);
