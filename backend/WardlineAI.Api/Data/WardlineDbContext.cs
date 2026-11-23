using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WardlineAI.Api.Services.Accounts;

namespace WardlineAI.Api.Data;

public class WardlineDbContext(DbContextOptions<WardlineDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<RiskAssessment> RiskAssessments => Set<RiskAssessment>();
    public DbSet<RiskAssessmentQuestion> RiskAssessmentQuestions => Set<RiskAssessmentQuestion>();
    public DbSet<ActionPlan> ActionPlans => Set<ActionPlan>();
    public DbSet<ActionPlanTask> ActionPlanTasks => Set<ActionPlanTask>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<DiaryInsights> DiaryInsights => Set<DiaryInsights>();
    public DbSet<RiskPredictions> RiskPredictions => Set<RiskPredictions>();
    public DbSet<ProgressSnapshot> ProgressSnapshots => Set<ProgressSnapshot>();
    public DbSet<Badge> Badges => Set<Badge>();
    public DbSet<UserBadge> UserBadges => Set<UserBadge>();
    public DbSet<UserPoints> UserPoints => Set<UserPoints>();
    public DbSet<ChallengeTemplate> ChallengeTemplates => Set<ChallengeTemplate>();
    public DbSet<DailyChallengeAssignment> DailyChallengeAssignments => Set<DailyChallengeAssignment>();
    public DbSet<SosEvent> SosEvents => Set<SosEvent>();
    public DbSet<TrustedContact> TrustedContacts => Set<TrustedContact>();
    public DbSet<SafeModeStatus> SafeModeStatuses => Set<SafeModeStatus>();
    public DbSet<SafeModeContact> SafeModeContacts => Set<SafeModeContact>();
    public DbSet<SafeModeLocation> SafeModeLocations => Set<SafeModeLocation>();
    public DbSet<CrisisResource> CrisisResources => Set<CrisisResource>();
    public DbSet<EducationalContent> EducationalContent => Set<EducationalContent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var idProperty = entityType.FindProperty("Id");
            if (idProperty is not null && idProperty.ClrType == typeof(Guid))
            {
                idProperty.SetDefaultValueSql("gen_random_uuid()");
                idProperty.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd;
            }
        }

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users", table =>
            {
                table.HasCheckConstraint(
                    "ck_users_mode",
                    $"mode IS NULL OR mode IN ('{string.Join("', '", UserModes.All)}')");

                // The database refuses a role the API does not know, so a bad
                // UPDATE by hand cannot invent a privilege level.
                table.HasCheckConstraint(
                    "ck_users_role",
                    $"role IN ('{string.Join("', '", UserRoles.All)}')");

                // Optional credentials are all three or none of them. A row with
                // a username but no hash would be an account nobody can log into
                // and nobody else can claim.
                table.HasCheckConstraint(
                    "ck_users_credentials_all_or_none",
                    "(username IS NULL AND normalized_username IS NULL AND password_hash IS NULL)"
                    + " OR (username IS NOT NULL AND normalized_username IS NOT NULL"
                    + " AND password_hash IS NOT NULL)");
            });

            entity.Property(e => e.Mode)
                .HasMaxLength(16)
                .HasConversion(
                    mode => UserModes.ToWire(mode!.Value),
                    value => UserModes.Parse(value));

            // Stored as the same text the wire uses, with a database default so
            // that rows written outside EF are "user" rather than invalid.
            entity.Property(e => e.Role)
                .HasMaxLength(16)
                .IsRequired()
                .HasDefaultValue(UserRole.User)
                .HasConversion(
                    role => UserRoles.ToWire(role),
                    value => UserRoles.Parse(value));

            entity.Property(e => e.Preferences)
                .HasColumnType("jsonb")
                .HasDefaultValueSql($"'{UserPreferences.Default.ToJson()}'::jsonb")
                .HasConversion(
                    preferences => preferences.ToJson(),
                    json => UserPreferences.FromJson(json),
                    new ValueComparer<UserPreferences>(
                        (left, right) => left!.Equals(right),
                        preferences => preferences.GetHashCode(),
                        preferences => preferences));
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");
            entity.HasIndex(e => e.DeletedAt);

            // Optional credentials; null for every anonymous user. Both name
            // columns are bounded by the username policy's maximum, and the
            // hash is left unbounded because its length is a property of
            // whatever format PasswordHasher<User> writes.
            entity.Property(e => e.Username).HasMaxLength(UsernamePolicy.MaxStoredLength);
            entity.Property(e => e.NormalizedUsername).HasMaxLength(UsernamePolicy.MaxStoredLength);

            // Filtered, so the many anonymous users with a null username do not
            // collide with each other -- Postgres would allow repeated NULLs in
            // a plain unique index too, but the filter also keeps the index to
            // the few rows that have a username at all.
            entity.HasIndex(e => e.NormalizedUsername)
                .IsUnique()
                .HasFilter("normalized_username IS NOT NULL");

        });

        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.ToTable("conversations", table => table.HasCheckConstraint(
                "ck_conversations_mode",
                $"mode IS NULL OR mode IN ('{string.Join("', '", UserModes.All)}')"));
            entity.Property(e => e.Title).HasMaxLength(255);
            entity.Property(e => e.Mode)
                .HasMaxLength(16)
                .HasConversion(
                    mode => UserModes.ToWire(mode!.Value),
                    value => UserModes.Parse(value));
            entity.Property(e => e.StartedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithMany(u => u.Conversations)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Message>(entity =>
        {
            entity.ToTable("messages");
            entity.Property(e => e.Role).HasMaxLength(20).IsRequired();
            // Nullable now: content lives in EncryptedContent, and this
            // column only holds rows the backfill has not moved yet.
            entity.Property(e => e.Content);
            entity.Property(e => e.EmotionTag).HasMaxLength(30);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(e => e.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RiskAssessment>(entity =>
        {
            entity.ToTable("risk_assessments");
            entity.Property(e => e.RiskLevel).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Answers).HasColumnType("jsonb");
            entity.Property(e => e.AssessedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithMany(u => u.RiskAssessments)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RiskAssessmentQuestion>(entity =>
        {
            entity.ToTable("risk_assessment_questions", table =>
            {
                table.HasCheckConstraint(
                    "ck_risk_assessment_questions_dimension",
                    $"dimension IN ('{string.Join("', '", RiskDimensions.All)}')");

                table.HasCheckConstraint(
                    "ck_risk_assessment_questions_kind",
                    $"kind IN ('{string.Join("', '", QuestionKinds.All)}')");
            });

            entity.Property(e => e.Prompt).IsRequired();

            entity.Property(e => e.Dimension)
                .HasMaxLength(32)
                .HasConversion(
                    dimension => RiskDimensions.ToWire(dimension),
                    value => RiskDimensions.Parse(value));

            entity.Property(e => e.Kind).HasMaxLength(16).IsRequired();

            entity.Property(e => e.Options)
                .HasColumnType("jsonb")
                .IsRequired()
                .HasConversion(
                    options => QuestionOptions.ToJson(options),
                    json => QuestionOptions.FromJson(json),
                    new ValueComparer<IReadOnlyList<QuestionOption>>(
                        (left, right) => QuestionOptions.ToJson(left!) == QuestionOptions.ToJson(right!),
                        options => QuestionOptions.ToJson(options).GetHashCode(),
                        options => QuestionOptions.FromJson(QuestionOptions.ToJson(options))));

            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasIndex(e => new { e.IsActive, e.DisplayOrder });
        });

        modelBuilder.Entity<ActionPlan>(entity =>
        {
            entity.ToTable("action_plans");
            entity.Property(e => e.Title).HasMaxLength(255).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Structure).HasColumnType("jsonb");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.RiskAssessment)
                .WithMany(r => r.ActionPlans)
                .HasForeignKey(e => e.RiskAssessmentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.User)
                .WithMany(u => u.ActionPlans)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => new { e.UserId, e.Status });
            entity.HasIndex(e => new { e.Status, e.LastAdaptedAt });
        });

        modelBuilder.Entity<ActionPlanTask>(entity =>
        {
            entity.ToTable("action_plan_tasks");
            entity.Property(e => e.Title).HasMaxLength(255).IsRequired();
            entity.Property(e => e.TemplateId).HasMaxLength(100);
            entity.Property(e => e.Tag).HasMaxLength(32);
            entity.Property(e => e.IsCompleted).HasDefaultValue(false);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.ActionPlan)
                .WithMany(p => p.Tasks)
                .HasForeignKey(e => e.ActionPlanId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.ActionPlanId, e.DueDate });
        });

        modelBuilder.Entity<JournalEntry>(entity =>
        {
            entity.ToTable("journal_entries");
            entity.Property(e => e.EntryDate).HasDefaultValueSql("CURRENT_DATE");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithMany(u => u.JournalEntries)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(e => e.ClientEntryId).HasMaxLength(64);

            entity.HasIndex(e => new { e.UserId, e.EntryDate });

            entity.HasIndex(e => new { e.UserId, e.ClientEntryId })
                .IsUnique()
                .HasFilter("client_entry_id IS NOT NULL");
        });

        modelBuilder.Entity<DiaryInsights>(entity =>
        {
            entity.ToTable("diary_insights", table => table.HasCheckConstraint(
                "ck_diary_insights_status",
                $"status IN ('{string.Join("', '", DiaryInsightStatuses.All)}')"));

            entity.Property(e => e.Status).HasMaxLength(32).IsRequired();

            entity.Property(e => e.Insights)
                .HasColumnType("jsonb")
                .HasDefaultValueSql($"'{DiaryInsightSet.Empty.ToJson()}'::jsonb")
                .HasConversion(
                    value => value.ToJson(),
                    json => DiaryInsightSet.FromJson(json),
                    new ValueComparer<DiaryInsightSet>(
                        (left, right) => left!.Equals(right),
                        value => value.GetHashCode(),
                        value => value));

            entity.Property(e => e.GeneratedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithOne(u => u.DiaryInsights)
                .HasForeignKey<DiaryInsights>(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.UserId).IsUnique();

            entity.HasIndex(e => e.GeneratedAt);
        });

        modelBuilder.Entity<RiskPredictions>(entity =>
        {
            entity.ToTable("risk_predictions", table => table.HasCheckConstraint(
                "ck_risk_predictions_status",
                $"status IN ('{string.Join("', '", RiskPredictionStatuses.All)}')"));

            entity.Property(e => e.Status).HasMaxLength(32).IsRequired();
            entity.Property(e => e.Prediction).HasMaxLength(32);

            entity.Property(e => e.GeneratedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithOne(u => u.RiskPredictions)
                .HasForeignKey<RiskPredictions>(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.UserId).IsUnique();

            entity.HasIndex(e => e.GeneratedAt);
        });

        modelBuilder.Entity<ProgressSnapshot>(entity =>
        {
            entity.ToTable("progress_snapshots");
            entity.Property(e => e.SnapshotDate).HasDefaultValueSql("CURRENT_DATE");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithMany(u => u.ProgressSnapshots)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => new { e.UserId, e.SnapshotDate }).IsUnique();
        });

        modelBuilder.Entity<Badge>(entity =>
        {
            entity.ToTable("badges");
            entity.HasIndex(e => e.Code).IsUnique();
            entity.Property(e => e.Code).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Name).HasMaxLength(255).IsRequired();
            entity.Property(e => e.IconUrl).HasMaxLength(500);
            entity.Property(e => e.Conditions).HasColumnType("jsonb");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<UserBadge>(entity =>
        {
            entity.ToTable("user_badges");
            entity.HasIndex(e => new { e.UserId, e.BadgeId }).IsUnique();
            entity.Property(e => e.AwardedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithMany(u => u.UserBadges)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Badge)
                .WithMany(b => b.UserBadges)
                .HasForeignKey(e => e.BadgeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserPoints>(entity =>
        {
            entity.ToTable("user_points");
            entity.HasIndex(e => e.UserId).IsUnique();
            entity.Property(e => e.TotalPoints).HasDefaultValue(0);
            entity.Property(e => e.Level).HasDefaultValue(1);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithOne(u => u.UserPoints)
                .HasForeignKey<UserPoints>(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ChallengeTemplate>(entity =>
        {
            entity.ToTable("challenge_templates", table => table.HasCheckConstraint(
                "ck_challenge_templates_completion_event",
                $"completion_event IN ('{string.Join("', '", ChallengeEventTypes.All)}')"));

            entity.HasIndex(e => e.Code).IsUnique();
            entity.Property(e => e.Code).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Title).HasMaxLength(255).IsRequired();

            entity.Property(e => e.CompletionEvent)
                .HasColumnName("completion_event")
                .HasMaxLength(32)
                .HasConversion(
                    eventType => ChallengeEventTypes.ToWire(eventType),
                    value => ChallengeEventTypes.Parse(value));

            entity.Property(e => e.RequiredCount).HasDefaultValue(1);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<DailyChallengeAssignment>(entity =>
        {
            entity.ToTable("daily_challenge_assignments");
            entity.Property(e => e.Progress).HasDefaultValue(0);
            entity.Property(e => e.IsCompleted).HasDefaultValue(false);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ChallengeTemplate)
                .WithMany(t => t.Assignments)
                .HasForeignKey(e => e.ChallengeTemplateId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => new { e.UserId, e.AssignedDate, e.ChallengeTemplateId }).IsUnique();

            entity.HasIndex(e => new { e.UserId, e.AssignedDate });
        });

        modelBuilder.Entity<SosEvent>(entity =>
        {
            entity.ToTable("sos_events");
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired();
            entity.Property(e => e.TriggeredAt).HasDefaultValueSql("now()");
            entity.Property(e => e.NotificationStatus).HasMaxLength(20);
            entity.Property(e => e.NotificationAttempts).HasDefaultValue(0);

            entity.HasOne(e => e.User)
                .WithMany(u => u.SosEvents)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TrustedContact>(entity =>
        {
            entity.ToTable("trusted_contacts");
            entity.Property(e => e.EncryptedName).HasColumnType("bytea").IsRequired();
            entity.Property(e => e.EncryptedPhoneNumber).HasColumnType("bytea").IsRequired();
            entity.Property(e => e.EncryptedEmail).HasColumnType("bytea");
            entity.Property(e => e.Relationship).HasMaxLength(100);
            entity.Property(e => e.Priority).HasDefaultValue(0);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithMany(u => u.TrustedContacts)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SafeModeStatus>(entity =>
        {
            entity.ToTable("safe_mode_statuses");
            entity.Property(e => e.IsActive).HasDefaultValue(false);
            entity.Property(e => e.PendingNotice).HasMaxLength(32);
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithOne(u => u.SafeModeStatus)
                .HasForeignKey<SafeModeStatus>(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.UserId).IsUnique();

            entity.HasIndex(e => new { e.IsActive, e.LastActivityAt });
        });

        modelBuilder.Entity<SafeModeContact>(entity =>
        {
            entity.ToTable("safe_mode_contacts");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.SafeModeStatus)
                .WithMany(s => s.DesignatedContacts)
                .HasForeignKey(e => e.SafeModeStatusId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.TrustedContact)
                .WithMany()
                .HasForeignKey(e => e.TrustedContactId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.SafeModeStatusId, e.TrustedContactId }).IsUnique();
        });

        modelBuilder.Entity<SafeModeLocation>(entity =>
        {
            entity.ToTable("safe_mode_locations");
            entity.Property(e => e.EncryptedLatitude).HasColumnType("bytea").IsRequired();
            entity.Property(e => e.EncryptedLongitude).HasColumnType("bytea").IsRequired();
            entity.Property(e => e.RecordedAt).HasDefaultValueSql("now()");

            entity.HasOne(e => e.User)
                .WithOne(u => u.SafeModeLocation)
                .HasForeignKey<SafeModeLocation>(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.UserId).IsUnique();
        });

        modelBuilder.Entity<CrisisResource>(entity =>
        {
            entity.ToTable("crisis_resources");
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).HasMaxLength(255).IsRequired();
            entity.Property(e => e.PhoneNumber).HasMaxLength(50);
            entity.Property(e => e.Url).HasMaxLength(500);
            entity.Property(e => e.Region).HasMaxLength(100);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<EducationalContent>(entity =>
        {
            entity.ToTable("educational_content", table => table.HasCheckConstraint(
                "ck_educational_content_content_type",
                $"content_type IN ('{string.Join("', '", EducationalContentTypes.All)}')"));

            entity.HasIndex(e => e.Slug).IsUnique();
            entity.Property(e => e.Title).HasMaxLength(255).IsRequired();
            entity.Property(e => e.Slug).HasMaxLength(255);

            entity.Property(e => e.ContentType)
                .HasColumnName("content_type")
                .HasMaxLength(32)
                .IsRequired()
                .HasConversion(
                    type => EducationalContentTypes.ToWire(type),
                    value => EducationalContentTypes.Parse(value));

            entity.Property(e => e.Body).HasColumnType("jsonb").IsRequired();

            entity.Property(e => e.TargetModes)
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'[]'::jsonb")
                .HasConversion(
                    modes => EducationalContentTargetModes.ToJson(modes),
                    json => EducationalContentTargetModes.FromJson(json),
                    new ValueComparer<IReadOnlyList<string>>(
                        (left, right) =>
                            EducationalContentTargetModes.ToJson(left!)
                            == EducationalContentTargetModes.ToJson(right!),
                        modes => EducationalContentTargetModes.ToJson(modes).GetHashCode(),
                        modes => EducationalContentTargetModes.FromJson(
                            EducationalContentTargetModes.ToJson(modes))));

            entity.Property(e => e.Category).HasMaxLength(100);
            entity.Property(e => e.IsPublished).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()");
        });

        SeedData.Apply(modelBuilder);
    }
}
