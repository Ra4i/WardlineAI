namespace WardlineAI.Api.Entities.Safety;

// The one location point Safe Mode keeps: wherever the user last was while it
// was on. One row per user, overwritten on every update rather than appended
// to, and deleted outright the moment Safe Mode turns off.
//
// This is the whole of the retention rule: no history table, nothing to sweep
// or expire on a timer, because there is never more than the single latest
// point to begin with — see SafeModeController.PostLocation and Deactivate.
public class SafeModeLocation
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    public User User { get; set; } = null!;
}
