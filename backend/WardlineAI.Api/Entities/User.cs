namespace WardlineAI.Api.Entities;

using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;
using RiskAssessmentEntity = WardlineAI.Api.Entities.RiskAssessment.RiskAssessment;

public class User
{
    public Guid Id { get; set; }

    public UserMode? Mode { get; set; }

    // Optional credentials. All three are null for an anonymous user, which is
    // every user until they ask for an account, and they stay null afterwards
    // for anyone who never does. Username keeps what was typed (case and all)
    // for display; NormalizedUsername is what is matched and uniquely indexed;
    // PasswordHash is PasswordHasher<User>'s self-describing format.
    //
    // Credentials hang off the same row rather than a table of their own, so
    // claiming an account cannot move anyone's data: the GUID is still the
    // primary key and still the only thing the session token carries.
    public string? Username { get; set; }

    public string? NormalizedUsername { get; set; }

    public string? PasswordHash { get; set; }

    // Not part of the credentials above: every user has a role, anonymous ones
    // included, and it is "user" for all of them. Only the seed command writes
    // "admin" -- no endpoint reads a role off a request or sets one, so there
    // is no path from the public API to a privilege.
    public UserRole Role { get; set; } = UserRole.User;

    public UserPreferences Preferences { get; set; } = UserPreferences.Default;

    public bool IsActive { get; set; } = true;
    public DateTimeOffset? DeletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<Conversation> Conversations { get; set; } = [];
    public ICollection<RiskAssessmentEntity> RiskAssessments { get; set; } = [];
    public ICollection<ActionPlanEntity> ActionPlans { get; set; } = [];
    public ICollection<JournalEntry> JournalEntries { get; set; } = [];

    public DiaryInsights? DiaryInsights { get; set; }

    public RiskPredictions? RiskPredictions { get; set; }

    public ICollection<ProgressSnapshot> ProgressSnapshots { get; set; } = [];
    public ICollection<UserBadge> UserBadges { get; set; } = [];
    public ICollection<SosEvent> SosEvents { get; set; } = [];
    public ICollection<TrustedContact> TrustedContacts { get; set; } = [];
    public UserPoints? UserPoints { get; set; }

    public SafeModeStatus? SafeModeStatus { get; set; }
    public SafeModeLocation? SafeModeLocation { get; set; }
}
