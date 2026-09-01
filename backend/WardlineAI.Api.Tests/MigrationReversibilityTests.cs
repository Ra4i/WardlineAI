using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Tests;

// Uses its own container: dropping the schema would break the shared fixture.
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
