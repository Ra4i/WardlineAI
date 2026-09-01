using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WardlineAI.Api.Data;

// Used by `dotnet ef` at design time. The connection string is only needed to
// build the model for `migrations add`; `database update` supplies a real one
// through configuration.
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<WardlineDbContext>
{
    public WardlineDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("Database__ConnectionString")
            ?? "Host=localhost;Database=wardlineai;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<WardlineDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new WardlineDbContext(options);
    }
}
