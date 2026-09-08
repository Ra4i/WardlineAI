using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class SchemaTests(PostgresFixture fixture)
{
    public static TheoryData<string, string[]> ExpectedTables => new()
    {
        {
            "users",
            ["id", "mode", "preferences", "is_active", "deleted_at", "created_at", "updated_at"]
        },
        {
            "risk_assessment_questions",
            [
                "id", "dimension", "prompt", "kind", "options", "display_order", "is_active",
                "created_at", "updated_at",
            ]
        },
        {
            "conversations",
            ["id", "user_id", "title", "started_at", "ended_at", "current_node_id", "created_at", "updated_at"]
        },
        { "messages", ["id", "conversation_id", "role", "content", "emotion_tag", "created_at"] },
        {
            "risk_assessments",
            ["id", "user_id", "risk_level", "score", "answers", "notes", "assessed_at", "created_at", "updated_at"]
        },
        {
            "action_plans",
            [
                "id", "risk_assessment_id", "user_id", "title", "status", "structure",
                "last_adapted_at", "created_at", "updated_at",
            ]
        },
        {
            "action_plan_tasks",
            [
                "id", "action_plan_id", "title", "description", "template_id", "tag",
                "is_completed", "due_date", "completed_at", "created_at", "updated_at",
            ]
        },
        {
            "journal_entries",
            [
                "id", "user_id", "entry_date", "mood", "craving", "used_today", "triggers",
                "what_helped", "note", "client_entry_id", "created_at", "updated_at",
            ]
        },
        {
            "diary_insights",
            [
                "id", "user_id", "status", "entry_count", "minimum_entries", "insights",
                "generated_at", "created_at", "updated_at",
            ]
        },
        {
            "progress_snapshots",
            [
                "id", "user_id", "snapshot_date", "mood", "craving", "used_today",
                "tasks_completed", "tasks_total", "sleep_hours", "activity_minutes",
                "created_at", "updated_at",
            ]
        },
        { "badges", ["id", "code", "name", "description", "icon_url", "conditions", "created_at", "updated_at"] },
        { "user_badges", ["id", "user_id", "badge_id", "awarded_at"] },
        { "user_points", ["id", "user_id", "total_points", "level", "created_at", "updated_at"] },
        {
            "sos_events",
            [
                "id", "user_id", "status", "details", "triggered_at", "resolved_at",
                "notification_status", "notification_attempts",
            ]
        },
        {
            "trusted_contacts",
            [
                "id", "user_id", "encrypted_name", "encrypted_phone_number", "encrypted_email",
                "relationship", "priority", "created_at", "updated_at",
            ]
        },
        {
            "safe_mode_statuses",
            [
                "id", "user_id", "is_active", "activated_at", "inactivity_threshold_minutes",
                "last_activity_at", "last_alert_sent_at", "updated_at",
            ]
        },
        { "safe_mode_contacts", ["id", "safe_mode_status_id", "trusted_contact_id", "created_at"] },
        { "safe_mode_locations", ["id", "user_id", "latitude", "longitude", "recorded_at"] },
        {
            "crisis_resources",
            ["id", "name", "description", "phone_number", "url", "region", "is_active", "created_at", "updated_at"]
        },
        {
            "educational_content",
            [
                "id", "title", "slug", "content_type", "body", "target_modes", "category", "is_published",
                "created_at", "updated_at",
            ]
        },
    };

    // The column list above already pins the table exactly, but this failure
    // reads as what it is — an anonymity regression — rather than as a diff.
    // WardlineAI users have no name, email, phone, birth date or password, and
    // the guarantee is that there is no column for one to be written to.
    [Fact]
    public async Task Users_table_has_no_identifying_columns()
    {
        var columns = await QueryStringsAsync(
            "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'users'");

        Assert.Empty(columns.Intersect(
            ["email", "password_hash", "display_name", "phone_number", "date_of_birth", "name", "username"],
            StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(ExpectedTables))]
    public async Task Table_has_expected_columns(string table, string[] expectedColumns)
    {
        var actual = await QueryStringsAsync(
            "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = @table",
            new NpgsqlParameter("table", table));

        Assert.Equal(expectedColumns.OrderBy(c => c), actual.OrderBy(c => c));
    }

    [Theory]
    [InlineData("users", "id", "uuid")]
    [InlineData("users", "preferences", "jsonb")]
    [InlineData("users", "created_at", "timestamp with time zone")]
    [InlineData("users", "deleted_at", "timestamp with time zone")]
    [InlineData("risk_assessments", "answers", "jsonb")]
    [InlineData("risk_assessment_questions", "options", "jsonb")]
    [InlineData("action_plans", "structure", "jsonb")]
    [InlineData("badges", "conditions", "jsonb")]
    [InlineData("educational_content", "body", "jsonb")]
    [InlineData("educational_content", "target_modes", "jsonb")]
    [InlineData("trusted_contacts", "encrypted_name", "bytea")]
    [InlineData("trusted_contacts", "encrypted_phone_number", "bytea")]
    [InlineData("trusted_contacts", "encrypted_email", "bytea")]
    public async Task Column_has_expected_type(string table, string column, string expectedType)
    {
        var actual = await QueryStringsAsync(
            """
            SELECT data_type FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = @table AND column_name = @column
            """,
            new NpgsqlParameter("table", table),
            new NpgsqlParameter("column", column));

        Assert.Equal(expectedType, Assert.Single(actual));
    }

    [Theory]
    [InlineData("conversations", "user_id", "users", "RESTRICT")]
    [InlineData("messages", "conversation_id", "conversations", "CASCADE")]
    [InlineData("risk_assessments", "user_id", "users", "RESTRICT")]
    [InlineData("action_plans", "risk_assessment_id", "risk_assessments", "CASCADE")]
    [InlineData("action_plans", "user_id", "users", "RESTRICT")]
    [InlineData("action_plan_tasks", "action_plan_id", "action_plans", "CASCADE")]
    [InlineData("journal_entries", "user_id", "users", "RESTRICT")]
    [InlineData("progress_snapshots", "user_id", "users", "RESTRICT")]
    [InlineData("user_badges", "user_id", "users", "RESTRICT")]
    [InlineData("user_badges", "badge_id", "badges", "CASCADE")]
    [InlineData("user_points", "user_id", "users", "RESTRICT")]
    [InlineData("sos_events", "user_id", "users", "RESTRICT")]
    [InlineData("trusted_contacts", "user_id", "users", "RESTRICT")]
    [InlineData("safe_mode_statuses", "user_id", "users", "RESTRICT")]
    [InlineData("safe_mode_locations", "user_id", "users", "RESTRICT")]
    [InlineData("safe_mode_contacts", "safe_mode_status_id", "safe_mode_statuses", "CASCADE")]
    [InlineData("safe_mode_contacts", "trusted_contact_id", "trusted_contacts", "CASCADE")]
    public async Task Foreign_key_targets_expected_table_with_expected_delete_rule(
        string table, string column, string referencedTable, string deleteRule)
    {
        var actual = await QueryStringsAsync(
            """
            SELECT ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.table_constraints tc
            JOIN information_schema.key_column_usage kcu
                ON tc.constraint_name = kcu.constraint_name
            JOIN information_schema.constraint_column_usage ccu
                ON tc.constraint_name = ccu.constraint_name
            JOIN information_schema.referential_constraints rc
                ON tc.constraint_name = rc.constraint_name
            WHERE tc.constraint_type = 'FOREIGN KEY'
              AND tc.table_name = @table
              AND kcu.column_name = @column
            """,
            new NpgsqlParameter("table", table),
            new NpgsqlParameter("column", column));

        Assert.Equal($"{referencedTable}:{deleteRule}", Assert.Single(actual));
    }

    [Theory]
    [InlineData("crisis_resources")]
    [InlineData("educational_content")]
    public async Task Standalone_reference_table_has_no_foreign_keys(string table)
    {
        var actual = await QueryStringsAsync(
            """
            SELECT constraint_name FROM information_schema.table_constraints
            WHERE constraint_type = 'FOREIGN KEY' AND table_name = @table
            """,
            new NpgsqlParameter("table", table));

        Assert.Empty(actual);
    }

    [Theory]
    [InlineData("problem")]
    [InlineData("parent")]
    [InlineData("friend")]
    public async Task Check_constraint_accepts_every_documented_mode(string mode)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            "INSERT INTO users (mode) VALUES (@mode) RETURNING id", connection);
        command.Parameters.Add(new NpgsqlParameter("mode", mode));

        Assert.NotNull(await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Check_constraint_rejects_a_mode_outside_the_enum()
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            "INSERT INTO users (mode) VALUES ('sibling')", connection);

        // Reaches the database even if the API layer is bypassed entirely.
        var exception = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal("23514", exception.SqlState);
        Assert.Contains("ck_users_mode", exception.Message);
    }

    [Fact]
    public async Task Seed_data_is_present()
    {
        await using var context = fixture.CreateContext();

        Assert.NotEmpty(await context.CrisisResources.ToListAsync());
        Assert.NotEmpty(await context.Badges.ToListAsync());
    }

    private async Task<List<string>> QueryStringsAsync(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);

        var results = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            results.Add(reader.GetString(0));
        }

        return results;
    }
}
