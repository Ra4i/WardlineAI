using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Tests;

public class MigrationReversibilityTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16").Build();

    public async Task InitializeAsync() => await _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();

    [Fact]
    public async Task Down_migration_removes_every_table()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        Assert.NotEmpty(await GetTableNamesAsync(context));

        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(Migration.InitialDatabase);

        var remaining = await GetTableNamesAsync(context);
        Assert.Equal(["__EFMigrationsHistory"], remaining);
    }

    // The brief's requirement, proved against a real upgrade rather than
    // asserted: rows that existed before the role column get 'user', so the
    // migration hands nobody a privilege.
    [Fact]
    public async Task The_role_migration_gives_every_existing_row_the_user_role()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        // The migration immediately before AdminRole.
        await migrator.MigrateAsync("20261110192205_OptionalCredentials");

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id, mode) VALUES
                ('33333333-3333-3333-3333-333333333333', 'problem'),
                ('44444444-4444-4444-4444-444444444444', NULL);
            """);

        await migrator.MigrateAsync("20261111204432_AdminRole");

        var roles = await context.Database
            .SqlQueryRaw<string>("SELECT role AS \"Value\" FROM users ORDER BY id")
            .ToListAsync();

        Assert.Equal(["user", "user"], roles);
    }

    private const string SeededIds =
        "'6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d01','6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d02','6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d03','6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d04','6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d05'";

    // A database from before this change holds the five seeded items next to
    // whatever an admin published and the drug A-Z. The upgrade takes out the
    // seeded five and nothing else.
    [Fact]
    public async Task The_cleanup_migration_removes_only_the_seeded_items()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync("20261111204432_AdminRole");

        Assert.Equal(5, await CountEducationAsync(context, $"id IN ({SeededIds})"));

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO educational_content (id, title, slug, content_type, body, target_modes, category, is_published)
            VALUES
                ('aaaaaaaa-0000-0000-0000-000000000001', 'Admin item', 'admin-item', 'video',
                 '{{"url":"https://example.org/a.mp4","durationSeconds":60}}', '["problem"]', 'Основи', true),
                ('aaaaaaaa-0000-0000-0000-000000000002', 'Admin draft', 'admin-draft', 'story',
                 '{{"paragraphs":["x"]}}', '[]', NULL, false),
                ('aaaaaaaa-0000-0000-0000-000000000003', 'Cannabis', 'kanabis', 'substance',
                 '{{"slug":"kanabis"}}', '[]', 'Азбука', true);
            """);

        await migrator.MigrateAsync();

        Assert.Equal(0, await CountEducationAsync(context, $"id IN ({SeededIds})"));
        Assert.Equal(0, await CountEducationAsync(context, "slug IN ('kakvo-e-triger','edin-truden-den','kak-da-reagirash-v-kriza','proveri-znaniyata-si','ne-sym-sam-v-tova')"));

        var survivors = await context.Database
            .SqlQueryRaw<string>("SELECT slug AS \"Value\" FROM educational_content ORDER BY slug")
            .ToListAsync();

        Assert.Equal(["admin-draft", "admin-item", "kanabis"], survivors);
    }

    // A database made from scratch ends with no item of its own: what the
    // Education tab shows is the drug A-Z (added at startup) plus what an admin publishes.
    [Fact]
    public async Task A_fresh_database_has_no_seeded_education_content()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        Assert.Equal(0, await CountEducationAsync(context, "true"));
    }

    // Down puts the five back, and migrating up again takes them out again.
    [Fact]
    public async Task The_cleanup_migration_reverses_and_reapplies()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync();
        await migrator.MigrateAsync("20261111204432_AdminRole");

        Assert.Equal(5, await CountEducationAsync(context, $"id IN ({SeededIds})"));

        await migrator.MigrateAsync();

        Assert.Equal(0, await CountEducationAsync(context, "true"));
    }

    private const string PreviousMigration = "20261122090000_RemoveSeededEducationContent";

    // Up rewrites the wording of exactly the two school questions (7 and 8:
    // both prompts, the options of 8) and nothing else; Down restores them.
    [Fact]
    public async Task The_wording_migration_changes_only_the_two_school_questions_and_reverses()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync(PreviousMigration);

        var before = await context.Database
            .SqlQueryRaw<string>("SELECT (id::text || '|' || prompt || '|' || options::text || '|' || display_order || '|' || is_active) AS \"Value\" FROM risk_assessment_questions ORDER BY id")
            .ToListAsync();
        Assert.Equal(12, before.Count);

        await migrator.MigrateAsync();

        var after = await context.Database
            .SqlQueryRaw<string>("SELECT (id::text || '|' || prompt || '|' || options::text || '|' || display_order || '|' || is_active) AS \"Value\" FROM risk_assessment_questions ORDER BY id")
            .ToListAsync();

        var changed = before.Zip(after).Where(pair => pair.First != pair.Second).ToList();
        Assert.Equal(2, changed.Count);
        Assert.All(changed, pair => Assert.Contains("-7e6f5a4b000", pair.First));
        Assert.Equal(
            ["3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0007", "3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0008"],
            changed.Select(pair => pair.Second.Split('|')[0]).ToList());

        Assert.Equal(
            "Колко често отсъстваш от училище/работа без основателна причина?",
            (await context.Database.SqlQueryRaw<string>("SELECT prompt AS \"Value\" FROM risk_assessment_questions WHERE id = '3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0007'").ToListAsync()).Single());

        var q8 = changed[1].Second.Split('|');
        Assert.Equal("Кое описва най-добре положението ти в училище/работа сега?", q8[1]);
        Assert.Contains("Имам проблеми с колегите/съучениците", q8[2]);
        Assert.Contains("Имам проблеми с отсъствията и/или дисциплината", q8[2]);

        // The option values (the scored part) are unchanged.
        Assert.Equal(
            [0, 1, 2, 3],
            System.Text.Json.JsonDocument.Parse(q8[2]).RootElement.EnumerateArray()
                .Select(o => o.GetProperty("value").GetInt32()).ToList());

        await migrator.MigrateAsync(PreviousMigration);

        var restored = await context.Database
            .SqlQueryRaw<string>("SELECT (id::text || '|' || prompt || '|' || options::text || '|' || display_order || '|' || is_active) AS \"Value\" FROM risk_assessment_questions ORDER BY id")
            .ToListAsync();
        Assert.Equal(before, restored);
    }

    // The model has no pending changes after all migrations: the exact check
    // that crashed the API at startup when the seed changed without a migration.
    [Fact]
    public async Task The_model_has_no_pending_changes_after_the_last_migration()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    // `where` is always a literal from this file, never input.
    // WardlineAI stopped sending anything to anyone. One migration drops what the
    // server kept for alerting and the contact e-mail column, and retires the
    // "reached_out" badge. Data in the dropped objects is lost for good; Down only
    // restores structure and the badge definition, never the awards.
    [Fact]
    public async Task The_remove_email_migration_drops_alerting_state_and_retires_the_badge_and_reverses()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync("20261125090000_AddSafeModePendingNotice");

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id, mode) VALUES ('55555555-5555-5555-5555-555555555555', 'problem');
            INSERT INTO trusted_contacts (id, user_id, encrypted_name, encrypted_phone_number, encrypted_email)
            VALUES ('66666666-6666-6666-6666-666666666666', '55555555-5555-5555-5555-555555555555', '', '', '');
            INSERT INTO safe_mode_statuses (id, user_id, is_active, inactivity_threshold_minutes)
            VALUES ('aaaaaaaa-2222-2222-2222-222222222222', '55555555-5555-5555-5555-555555555555', true, 30);
            INSERT INTO safe_mode_contacts (id, safe_mode_status_id, trusted_contact_id)
            VALUES ('bbbbbbbb-2222-2222-2222-222222222222', 'aaaaaaaa-2222-2222-2222-222222222222', '66666666-6666-6666-6666-666666666666');
            INSERT INTO sos_events (id, user_id, status) VALUES ('cccccccc-2222-2222-2222-222222222222', '55555555-5555-5555-5555-555555555555', 'triggered');
            INSERT INTO user_badges (id, user_id, badge_id)
            VALUES ('dddddddd-2222-2222-2222-222222222222', '55555555-5555-5555-5555-555555555555', '8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e04'),
                   ('dddddddd-3333-3333-3333-333333333333', '55555555-5555-5555-5555-555555555555', '8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e05');
            """);

        var badgesBefore = await CountAsync(context, "badges");

        await migrator.MigrateAsync();

        var tables = await GetTableNamesAsync(context);
        Assert.DoesNotContain("sos_events", tables);
        Assert.DoesNotContain("safe_mode_statuses", tables);
        Assert.DoesNotContain("safe_mode_contacts", tables);
        Assert.DoesNotContain("safe_mode_locations", tables);

        Assert.Empty(await ColumnsAsync(context, "trusted_contacts", "encrypted_email"));
        Assert.Equal(1, await CountAsync(context, "trusted_contacts"));

        Assert.Equal(badgesBefore - 1, await CountAsync(context, "badges"));
        Assert.Equal(0, await CountAsync(context, "badges WHERE code = 'reached_out'"));
        Assert.Equal(1, await CountAsync(context, "user_badges"));
        Assert.Equal(1, await CountAsync(context, "user_badges WHERE badge_id = '8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e05'"));

        await migrator.MigrateAsync("20261125090000_AddSafeModePendingNotice");

        tables = await GetTableNamesAsync(context);
        Assert.Contains("sos_events", tables);
        Assert.Contains("safe_mode_statuses", tables);
        Assert.Contains("safe_mode_contacts", tables);
        Assert.Contains("safe_mode_locations", tables);
        Assert.Equal(0, await CountAsync(context, "sos_events"));
        Assert.Equal(0, await CountAsync(context, "safe_mode_statuses"));

        Assert.Equal(["encrypted_email"], await ColumnsAsync(context, "trusted_contacts", "encrypted_email"));
        Assert.Equal(0, await CountAsync(context, "trusted_contacts WHERE encrypted_email IS NOT NULL"));

        // The definition is back, the awards are not.
        Assert.Equal(1, await CountAsync(context, "badges WHERE code = 'reached_out'"));
        Assert.Equal(0, await CountAsync(context, "user_badges WHERE badge_id = '8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e04'"));
        Assert.Equal(1, await CountAsync(context, "users"));

        // And up again.
        await migrator.MigrateAsync();
        Assert.Equal(0, await CountAsync(context, "badges WHERE code = 'reached_out'"));
    }

    // The parents' chat adds two tables and touches nothing else. Up leaves
    // every existing row alone; Down drops both tables and what they hold (the
    // header of the migration says so); and up again brings them back empty.
    [Fact]
    public async Task The_peer_chat_migration_only_adds_and_reverses_by_dropping_its_two_tables()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync("20261126090000_RemoveEmailAndAlerting");

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id, mode) VALUES
                ('11111111-1111-1111-1111-111111111111', 'parent'),
                ('22222222-2222-2222-2222-222222222222', 'parent');
            """);

        var tablesBefore = await GetTableNamesAsync(context);
        Assert.DoesNotContain("peer_messages", tablesBefore);

        await migrator.MigrateAsync();

        var tables = await GetTableNamesAsync(context);
        Assert.Contains("peer_messages", tables);
        Assert.Contains("peer_message_reports", tables);
        Assert.Equal(tablesBefore.Concat(["peer_messages", "peer_message_reports"]).Order(), tables.Order());
        Assert.Equal(2, await CountAsync(context, "users"));

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO peer_messages (user_id, pseudonym, encrypted_body)
            VALUES ('11111111-1111-1111-1111-111111111111', 'Родител 1234', '\x00');
            INSERT INTO peer_message_reports (message_id, reporter_id)
            SELECT id, '22222222-2222-2222-2222-222222222222' FROM peer_messages;
            """);

        Assert.Equal(1, await CountAsync(context, "peer_messages"));
        Assert.Equal(1, await CountAsync(context, "peer_message_reports"));

        // Deleting the message takes its report (ON DELETE CASCADE).
        await context.Database.ExecuteSqlRawAsync("DELETE FROM peer_messages;");
        Assert.Equal(0, await CountAsync(context, "peer_message_reports"));

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO peer_messages (user_id, pseudonym, encrypted_body)
            VALUES ('11111111-1111-1111-1111-111111111111', 'Родител 1234', '\x00');
            """);

        // Down: both tables and their rows are gone, everything else is as it was.
        await migrator.MigrateAsync("20261126090000_RemoveEmailAndAlerting");

        Assert.Equal(tablesBefore.Order(), (await GetTableNamesAsync(context)).Order());
        Assert.Equal(2, await CountAsync(context, "users"));

        // Up again: back, and empty.
        await migrator.MigrateAsync();

        Assert.Equal(0, await CountAsync(context, "peer_messages"));
        Assert.Equal(0, await CountAsync(context, "peer_message_reports"));
    }

#pragma warning disable EF1002
    private static async Task<int> CountEducationAsync(WardlineDbContext context, string where) =>
        (await context.Database
            .SqlQueryRaw<int>($"SELECT count(*)::int AS \"Value\" FROM educational_content WHERE {where}")
            .ToListAsync()).Single();
#pragma warning restore EF1002

    // And the column really is constrained, so no UPDATE can invent a role.
    [Fact]
    public async Task The_role_column_refuses_a_value_the_api_does_not_know()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO users (id) VALUES ('55555555-5555-5555-5555-555555555555');");

        await Assert.ThrowsAnyAsync<Exception>(() => context.Database.ExecuteSqlRawAsync(
            "UPDATE users SET role = 'superuser' WHERE id = '55555555-5555-5555-5555-555555555555';"));
    }

    // Conversations from before per-persona chats take their user's current
    // mode, so reopening the chat after the upgrade resumes them.
    [Fact]
    public async Task Conversation_memory_migration_backfills_the_mode_from_the_user()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync("20261018184715_AddSubstanceContentType");

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id, mode) VALUES
                ('11111111-1111-1111-1111-111111111111', 'parent'),
                ('22222222-2222-2222-2222-222222222222', NULL);
            INSERT INTO conversations (id, user_id) VALUES
                ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', '11111111-1111-1111-1111-111111111111'),
                ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', '22222222-2222-2222-2222-222222222222');
            """);

        await migrator.MigrateAsync("20261025202526_ConversationMemory");

        var modes = await context.Database
            .SqlQueryRaw<string?>("SELECT mode AS \"Value\" FROM conversations ORDER BY id")
            .ToListAsync();

        Assert.Equal(["parent", null], modes);
    }

    // The credentials columns are added to a table that already has rows, and
    // every one of those rows is an anonymous user who must be left alone -- by
    // the migration up, by the unique index, and by the migration back down.
    [Fact]
    public async Task The_credentials_migration_leaves_existing_anonymous_users_untouched_both_ways()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync("20261109144303_EncryptChatContent");

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id, mode) VALUES
                ('11111111-1111-1111-1111-111111111111', 'problem'),
                ('22222222-2222-2222-2222-222222222222', NULL),
                ('33333333-3333-3333-3333-333333333333', 'parent');
            """);

        await migrator.MigrateAsync("20261110192205_OptionalCredentials");

        // Still there, still anonymous, mode intact.
        var after = await context.Database
            .SqlQueryRaw<string>(
                """
                SELECT (mode || ':' || coalesce(username, '-')
                        || ':' || coalesce(normalized_username, '-')
                        || ':' || coalesce(password_hash, '-')) AS "Value"
                FROM users WHERE mode IS NOT NULL ORDER BY id
                """)
            .ToListAsync();

        Assert.Equal(["problem:-:-:-", "parent:-:-:-"], after);
        Assert.Equal(3, await CountUsersAsync(context));

        await migrator.MigrateAsync("20261109144303_EncryptChatContent");

        // And back down: the rows survive, the columns are gone.
        Assert.Equal(3, await CountUsersAsync(context));

        Assert.Empty(
            await context.Database
                .SqlQueryRaw<string>(
                    """
                    SELECT column_name AS "Value" FROM information_schema.columns
                    WHERE table_name = 'users' AND column_name IN
                        ('username', 'normalized_username', 'password_hash')
                    """)
                .ToListAsync());
    }

    // The index is filtered, so the anonymous majority -- every row with a null
    // username -- is outside it and cannot collide.
    [Fact]
    public async Task The_unique_index_refuses_a_repeated_username_and_allows_any_number_of_nulls()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id) VALUES
                ('aaaaaaaa-0000-0000-0000-000000000001'),
                ('aaaaaaaa-0000-0000-0000-000000000002'),
                ('aaaaaaaa-0000-0000-0000-000000000003');
            """);

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id, username, normalized_username, password_hash)
            VALUES ('bbbbbbbb-0000-0000-0000-000000000001', 'Ivan', 'ivan', 'not-a-real-hash');
            """);

        var duplicate = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO users (id, username, normalized_username, password_hash)
                VALUES ('bbbbbbbb-0000-0000-0000-000000000002', 'IVAN', 'ivan', 'not-a-real-hash');
                """));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicate.SqlState);
    }

    // A username with no hash, or a hash with no username, is not a state the
    // app can produce; the check constraint makes it one the database refuses.
    [Theory]
    // A username with no hash.
    [InlineData(
        "INSERT INTO users (id, username, normalized_username, password_hash) "
        + "VALUES ('cccccccc-0000-0000-0000-000000000001', 'Ivan', 'ivan', NULL);")]
    // A hash with no username.
    [InlineData(
        "INSERT INTO users (id, username, normalized_username, password_hash) "
        + "VALUES ('cccccccc-0000-0000-0000-000000000002', NULL, NULL, 'not-a-real-hash');")]
    // A display name with neither of the other two.
    [InlineData(
        "INSERT INTO users (id, username, normalized_username, password_hash) "
        + "VALUES ('cccccccc-0000-0000-0000-000000000003', 'Ivan', NULL, NULL);")]
    public async Task Half_a_set_of_credentials_is_refused(string insert)
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var refused = await Assert.ThrowsAsync<PostgresException>(
            () => context.Database.ExecuteSqlRawAsync(insert));

        Assert.Equal(PostgresErrorCodes.CheckViolation, refused.SqlState);
    }

    private static Task<int> CountUsersAsync(WardlineDbContext context) =>
        context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM users").SingleAsync();

    // The Safe Mode location changes from two plain doubles to encrypted columns.
    // A plain row from before cannot be encrypted in SQL, so Up drops it (the app
    // writes a fresh encrypted one on its next ping) -- and, importantly, no
    // plain coordinate survives in the table.
    [Fact]
    public async Task The_location_encryption_migration_drops_plain_rows_and_reverses()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync("20261109144303_EncryptChatContent");

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id, mode) VALUES ('77777777-7777-7777-7777-777777777777', 'problem');
            INSERT INTO safe_mode_locations (id, user_id, latitude, longitude)
            VALUES ('88888888-8888-8888-8888-888888888888', '77777777-7777-7777-7777-777777777777', 42.6977, 23.3217);
            """);

        await migrator.MigrateAsync("20261125090000_AddSafeModePendingNotice");

        Assert.Equal(0, await CountAsync(context, "safe_mode_locations"));
        Assert.Equal(
            ["encrypted_latitude", "encrypted_longitude"],
            await ColumnsAsync(context, "safe_mode_locations", "encrypted_latitude", "encrypted_longitude", "latitude", "longitude"));

        await migrator.MigrateAsync("20261109144303_EncryptChatContent");

        Assert.Equal(
            ["latitude", "longitude"],
            await ColumnsAsync(context, "safe_mode_locations", "encrypted_latitude", "encrypted_longitude", "latitude", "longitude"));

        // And up again, leaving the user untouched throughout.
        await migrator.MigrateAsync();
        Assert.Equal(1, await CountAsync(context, "users"));
    }

    // The notice column is new and nullable: a user already in Safe Mode keeps
    // their row, with no notice, and Down removes only the column.
    [Fact]
    public async Task The_pending_notice_migration_keeps_existing_rows_and_reverses()
    {
        await using var context = CreateContext();
        var migrator = context.Database.GetService<IMigrator>();

        await migrator.MigrateAsync("20261124090000_EncryptSafeModeLocation");

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO users (id, mode) VALUES ('99999999-9999-9999-9999-999999999999', 'problem');
            INSERT INTO safe_mode_statuses (id, user_id, is_active, inactivity_threshold_minutes)
            VALUES ('aaaaaaaa-1111-1111-1111-111111111111', '99999999-9999-9999-9999-999999999999', true, 30);
            """);

        await migrator.MigrateAsync("20261125090000_AddSafeModePendingNotice");

        Assert.Equal(1, await CountAsync(context, "safe_mode_statuses"));
        Assert.Equal(
            ["pending_notice"],
            await ColumnsAsync(context, "safe_mode_statuses", "pending_notice"));
        Assert.Equal(
            0,
            (await context.Database
                .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM safe_mode_statuses WHERE pending_notice IS NOT NULL")
                .ToListAsync()).Single());

        await migrator.MigrateAsync("20261124090000_EncryptSafeModeLocation");

        Assert.Empty(await ColumnsAsync(context, "safe_mode_statuses", "pending_notice"));
        Assert.Equal(1, await CountAsync(context, "safe_mode_statuses"));
    }

#pragma warning disable EF1002
    private static async Task<int> CountAsync(WardlineDbContext context, string table) =>
        (await context.Database
            .SqlQueryRaw<int>($"SELECT count(*)::int AS \"Value\" FROM {table}")
            .ToListAsync()).Single();
#pragma warning restore EF1002

    private static async Task<List<string>> ColumnsAsync(
        WardlineDbContext context, string table, params string[] candidates)
    {
        var present = await context.Database
            .SqlQueryRaw<string>(
                "SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name = {0} ORDER BY column_name",
                table)
            .ToListAsync();

        return [.. present.Where(candidates.Contains)];
    }

    private static async Task<List<string>> GetTableNamesAsync(WardlineDbContext context)
    {
        var connection = context.Database.GetDbConnection();
        await context.Database.OpenConnectionAsync();

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' ORDER BY table_name";

        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private WardlineDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<WardlineDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options;

        return new WardlineDbContext(options);
    }
}
