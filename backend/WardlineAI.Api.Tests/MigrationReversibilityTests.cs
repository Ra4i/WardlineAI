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
