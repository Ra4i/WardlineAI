namespace WardlineAI.Api.Entities;

using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;
using RiskAssessmentEntity = WardlineAI.Api.Entities.RiskAssessment.RiskAssessment;

public class User
{
    public Guid Id { get; set; }

    public UserMode? Mode { get; set; }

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
