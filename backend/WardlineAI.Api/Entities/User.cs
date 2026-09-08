namespace WardlineAI.Api.Entities;

using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;
using RiskAssessmentEntity = WardlineAI.Api.Entities.RiskAssessment.RiskAssessment;

public class User
{
    public Guid Id { get; set; }

    // There is deliberately no name, email, phone, date of birth or password
    // here, and no column for one either. A WardlineAI account is anonymous:
    // POST /session creates a row whose only content is an opaque id, the
    // user's mode, their preferences and timestamps.
    //
    // Nullable columns for a future "claim your account" flow were the earlier
    // shape, and they were the wrong one — a column that exists is a column
    // something eventually writes to, and the guarantee this app makes to the
    // people using it is that there is nothing here to leak. Identity, if it is
    // ever wanted, belongs in its own table added deliberately.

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
    public ICollection<RiskAssessmentEntity> RiskAssessments { get; set; } = [];
    public ICollection<ActionPlanEntity> ActionPlans { get; set; } = [];
    public ICollection<JournalEntry> JournalEntries { get; set; } = [];

    // The current reading of that diary, or null until one has been taken. One,
    // not many: insights are a current reading rather than a history — see
    // DiaryInsights.
    public DiaryInsights? DiaryInsights { get; set; }

    // The current cross-signal forecast from diary, chat and task history —
    // TASK-021. One, not many, for the same reason as DiaryInsights: a
    // forecast is a current reading, replaced rather than accumulated.
    public RiskPredictions? RiskPredictions { get; set; }

    public ICollection<ProgressSnapshot> ProgressSnapshots { get; set; } = [];
    public ICollection<UserBadge> UserBadges { get; set; } = [];
    public ICollection<SosEvent> SosEvents { get; set; } = [];
    public ICollection<TrustedContact> TrustedContacts { get; set; } = [];
    public UserPoints? UserPoints { get; set; }

    // Safe Mode (TASK-023). One status row and one cached location per user —
    // both are current state, not history, the same reasoning as
    // DiaryInsights and RiskPredictions above.
    public SafeModeStatus? SafeModeStatus { get; set; }
    public SafeModeLocation? SafeModeLocation { get; set; }
}
