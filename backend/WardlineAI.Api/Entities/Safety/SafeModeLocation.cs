namespace WardlineAI.Api.Entities.Safety;

public class SafeModeLocation
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    public User User { get; set; } = null!;
}
