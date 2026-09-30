namespace WardlineAI.Maui.Services.Gamification;

public interface ISeenBadgesStore
{
    IReadOnlySet<string> SeenCodes { get; }

    void MarkSeen(IEnumerable<string> codes);
}
