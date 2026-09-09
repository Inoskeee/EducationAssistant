namespace EducationAssistant.Domain.Education;

public sealed class StudentGroup
{
    private StudentGroup() { }

    public int Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public int StreamId { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static StudentGroup Create(int streamId, string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Group code is required", nameof(code));

        return new StudentGroup
        {
            Code = code.Trim(),
            StreamId = streamId,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
