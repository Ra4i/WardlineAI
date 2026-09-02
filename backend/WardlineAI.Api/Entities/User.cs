namespace WardlineAI.Api.Entities;

public class User
{
    public Guid Id { get; set; }

    // Nullable by design. A WardlineAI account is anonymous: POST /session
    // creates a row whose only content is an opaque id and timestamps. These
    // columns exist for a future opt-in "claim your account" flow and stay
    // null until the user chooses to supply them.
    public string? Email { get; set; }
    public string? PasswordHash { get; set; }
    public string? DisplayName { get; set; }
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }

    // Null until the user picks one on the mode-selection screen.
    public UserMode? Mode { get; set; }

    // Never null: a new user starts on the documented defaults. Typed rather
    // than a raw JSON string so features reading a preference cannot be handed
    // something arbitrary — see UserPreferences.
    public UserPreferences Preferences { get; set; } = UserPreferences.Default;

    public bool IsActive { get; set; } = true;
    public DateTimeOffset? DeletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<Conversation> Conversations { get; set; } = [];
    public ICollection<RiskAssessment> RiskAssessments { get; set; } = [];
    public ICollection<ActionPlan> ActionPlans { get; set; } = [];
    public ICollection<JournalEntry> JournalEntries { get; set; } = [];
    public ICollection<ProgressSnapshot> ProgressSnapshots { get; set; } = [];
    public ICollection<UserBadge> UserBadges { get; set; } = [];
    public ICollection<SosEvent> SosEvents { get; set; } = [];
    public ICollection<TrustedContact> TrustedContacts { get; set; } = [];
    public UserPoints? UserPoints { get; set; }
}
