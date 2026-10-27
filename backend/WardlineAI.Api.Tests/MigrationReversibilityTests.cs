using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
