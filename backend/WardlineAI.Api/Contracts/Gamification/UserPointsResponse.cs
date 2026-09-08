namespace WardlineAI.Api.Contracts.Gamification;

// Level, LevelTitle and PointsToNextLevel are all derived from TotalPoints by
// GamificationLevels — TASK-028's thresholds live there, not here.
// PointsToNextLevel is null at the last threshold: there is nothing further
// to close.
public sealed record UserPointsResponse(int TotalPoints, int Level, string LevelTitle, int? PointsToNextLevel);
