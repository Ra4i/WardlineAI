namespace WardlineAI.Maui.Services.Gamification;

// Which badge codes this device has already shown a celebration for. Split
// from its implementation the way IConsentStore is from
// DevicePreferencesConsentStore, so GamificationCelebration's use of it stays
// testable off a device.
public interface ISeenBadgesStore
{
    IReadOnlySet<string> SeenCodes { get; }

    void MarkSeen(IEnumerable<string> codes);
}
