using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Gamification;

public sealed record UserPoints(
    [property: JsonPropertyName("totalPoints")] int TotalPoints,
    [property: JsonPropertyName("level")] int Level);
