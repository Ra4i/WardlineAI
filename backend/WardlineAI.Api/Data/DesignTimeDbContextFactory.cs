using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Data;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<WardlineDbContext>
{
    public WardlineDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("Database__ConnectionString")
            ?? "Host=localhost;Database=wardlineai;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<WardlineDbContext>()
            .UseNpgsql(PostgresConnectionString.ToNpgsql(connectionString))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new WardlineDbContext(options);
    }
}
