namespace EducationAssistant.Domain.Labs;

public sealed class LaboratoryWork
{
    private LaboratoryWork() { }

    public int Id { get; private set; }
    public int Number { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset? DeadlineUtc { get; private set; }
    public int DefaultMaxAttempts { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    // Navigation properties
    public IReadOnlyList<LaboratoryWorkStreamAssignment> StreamAssignments { get; private set; }
        = new List<LaboratoryWorkStreamAssignment>();

    public LaboratoryWorkAssignmentFile? AssignmentFile { get; private set; }

    public void Update(string title, string? description, DateTimeOffset? deadlineUtc, int defaultMaxAttempts)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required", nameof(title));
        if (defaultMaxAttempts <= 0)
            throw new ArgumentException("DefaultMaxAttempts must be positive", nameof(defaultMaxAttempts));

        Title = title.Trim();
        Description = description;
        DeadlineUtc = deadlineUtc;
        DefaultMaxAttempts = defaultMaxAttempts;
    }

    public static LaboratoryWork Create(
        int number,
        string title,
        string? description = null,
        DateTimeOffset? deadlineUtc = null,
        int defaultMaxAttempts = 3)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required", nameof(title));
        if (defaultMaxAttempts <= 0)
            throw new ArgumentException("DefaultMaxAttempts must be positive", nameof(defaultMaxAttempts));

        return new LaboratoryWork
        {
            Number = number,
            Title = title.Trim(),
            Description = description,
            IsActive = true,
            DeadlineUtc = deadlineUtc,
            DefaultMaxAttempts = defaultMaxAttempts,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
