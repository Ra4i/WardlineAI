namespace WardlineAI.Api.Contracts.Gamification;

// One of today's assigned challenges, as the dashboard's challenges card
// renders it. Progress and RequiredCount let the client show "1 of 2" for a
// challenge that needs more than one occurrence, without it knowing anything
// about what kind of event is being counted.
public sealed record ChallengeResponse(
    string ChallengeId,
    string Code,
    string Title,
    string? Description,
    bool IsCompleted,
    int Progress,
    int RequiredCount);
