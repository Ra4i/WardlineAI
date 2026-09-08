namespace WardlineAI.Api.Contracts.Gamification;

// Level is always 1 today: TASK-028 owns computing it from points, and
// nothing here does that yet.
public sealed record UserPointsResponse(int TotalPoints, int Level);
