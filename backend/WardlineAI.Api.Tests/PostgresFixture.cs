using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Tests;


// Throwaway PostgreSQL instance with migrations applied, shared by the schema tests.
public class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        // Applying migrations again must be a no-op rather than an error.
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    public WardlineDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<WardlineDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new WardlineDbContext(options);
    }
}

[CollectionDefinition(nameof(PostgresCollection))]
public class PostgresCollection : ICollectionFixture<PostgresFixture>;
