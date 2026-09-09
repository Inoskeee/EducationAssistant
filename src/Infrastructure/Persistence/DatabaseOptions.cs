namespace EducationAssistant.Infrastructure.Persistence;

/// <summary>Bound from the <c>Database</c> configuration section.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply pending EF Core migrations on startup. Default: true.</summary>
    public bool MigrateOnStartup { get; set; } = true;

    /// <summary>Insert demo stream/groups/users when the users table is empty. Never enable in production.</summary>
    public bool SeedDemoData { get; set; }

    /// <summary>Password given to every demo account.</summary>
    public string DemoPassword { get; set; } = "Demo123!";
}
