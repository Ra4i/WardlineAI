using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// How generous each rate-limit window is — TASK-032. Every number here is
// sized to be far above anything a real person moving through the app
// normally would ever produce, and far below what a script hammering one
// endpoint would. The two safety-critical surfaces get their own, separate
// tuning:
//
//   SOS (SosPermitLimit/SosWindowSeconds) is deliberately generous in
//   absolute terms — a person in genuine crisis pressing the button more
//   than once because they were not sure it registered must never be the
//   thing that gets throttled. Twenty triggers in five minutes is far more
//   than any real use of this feature produces; it exists to stop a script,
//   not a distressed human.
//
//   Chat (ChatPermitLimit/ChatWindowSeconds) governs ChatHub.SendMessage —
//   see ChatRateLimiter for why this cannot be the same middleware-based
//   mechanism the REST endpoints use. Thirty messages a minute is a faster
//   pace than anyone types a real conversation at.
//
// Everything else uses the Default* pair, applied globally per token.
public class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    [Range(1, 1_000_000)]
    public int DefaultPermitLimit { get; set; } = 120;

    [Range(1, 3600)]
    public int DefaultWindowSeconds { get; set; } = 60;

    [Range(1, 1_000_000)]
    public int SosPermitLimit { get; set; } = 20;

    [Range(1, 3600)]
    public int SosWindowSeconds { get; set; } = 300;

    [Range(1, 1_000_000)]
    public int ChatPermitLimit { get; set; } = 30;

    [Range(1, 3600)]
    public int ChatWindowSeconds { get; set; } = 60;

    // How many requests may queue rather than being rejected outright once a
    // window is full — small and processed oldest-first, so a short
    // legitimate burst (a screen that fires several GETs at once on load)
    // waits a moment instead of one of them being refused outright.
    [Range(0, 1000)]
    public int QueueLimit { get; set; } = 5;
}
