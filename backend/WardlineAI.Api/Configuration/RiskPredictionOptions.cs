using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// How often risk is forecast, and over how much history.
//
// Everything here is about scheduling and volume — when the nightly sweep
// runs, how much diary/chat/task history goes over the wire, how often one
// person's forecast may be retaken. What the forecast actually is — the
// trained model's classification and how confident to be in it — is genuine
// ML inference and stays entirely in the AI service (app/risk_predictor.py,
// app/risk_predictor_labels.py); nothing in this file influences it. The
// same split DiaryInsightsOptions keeps against DiaryInsightsAnalyzer, except
// that feature's logic moved into this backend and this one's has not,
// because this one is a trained model rather than a deterministic rule.
public class RiskPredictionOptions
{
    public const string SectionName = "RiskPrediction";

    // Whether forecasts are recomputed in the background at all.
    //
    // One switch, and this feature has only the nightly sweep — no on-demand
    // path exists, and none should: TASK-021 requires this to run as a
    // scheduled job and never inline with a live chat turn or a diary save.
    // Off, nothing recomputes on its own, which is what lets a test drive the
    // exact code path the schedule takes without a background timer racing
    // its assertions.
    public bool Enabled { get; set; } = true;

    // The hour, UTC, the nightly sweep starts.
    //
    // After both diary insights and task adaptation, so all three background
    // sweeps do not compete for the AI service at once, and — like the
    // others — in the small hours so a forecast is waiting when someone
    // opens the app rather than appearing under their finger.
    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 6;

    // How much history goes over, in each of the three sources. Four weeks:
    // long enough to hold three or four of each weekday and several
    // occurrences of a recurring trigger or emotion, short enough that a
    // forecast describes the person someone is now.
    [Range(7, 365)]
    public int WindowDays { get; set; } = 28;

    // Ceilings on rows per request, one per source, since the AI service
    // truncates to its own maximum as well and this is purely about the size
    // of the HTTP body.
    [Range(1, 1000)]
    public int MaxDiaryEntries { get; set; } = 300;

    [Range(1, 1000)]
    public int MaxChatSignals { get; set; } = 500;

    [Range(1, 1000)]
    public int MaxTaskSignals { get; set; } = 500;

    // The least time between two forecasts of one person.
    //
    // Twelve hours: longer than diary insights' six, because a forecast is a
    // stronger claim drawn from three sources rather than one, and does not
    // need to catch up with a single day's writing the way a diary reading
    // does. Shorter than a full day, so a person active late one night still
    // sees an updated forecast by the following evening's sweep rather than
    // waiting a full cycle.
    [Range(1, 168)]
    public int MinimumHoursBetweenRuns { get; set; } = 12;

    // The most people one sweep will forecast for, so a night that falls
    // behind fails visibly in the logs rather than by running until morning.
    [Range(1, 100000)]
    public int MaxUsersPerRun { get; set; } = 500;
}
