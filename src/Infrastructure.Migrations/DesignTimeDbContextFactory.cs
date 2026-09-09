using EducationAssistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace EducationAssistant.Infrastructure.Migrations;

/// <summary>
/// Design-time factory for <c>dotnet ef</c> commands run with this project as the startup project.
/// Connection string resolution order (last wins):
/// appsettings.json → appsettings.Local.json (gitignored) → env var <c>ConnectionStrings__Postgres</c> (or legacy <c>EA_POSTGRES</c>).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<EducationAssistantDbContext>
{
    public EducationAssistantDbContext CreateDbContext(string[] args)
    {
        var basePath = File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json"))
            ? Directory.GetCurrentDirectory()
            : AppContext.BaseDirectory;

        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var cs = Environment.GetEnvironmentVariable("EA_POSTGRES")
                 ?? configuration.GetConnectionString("Postgres")
                 ?? throw new InvalidOperationException(
                     "Connection string 'Postgres' is not configured. Set it in appsettings.Local.json or env var ConnectionStrings__Postgres.");

        var options = new DbContextOptionsBuilder<EducationAssistantDbContext>()
            .UseNpgsql(cs, o => o.MigrationsAssembly("Infrastructure.Migrations"))
            .Options;

        return new EducationAssistantDbContext(options);
    }
}
