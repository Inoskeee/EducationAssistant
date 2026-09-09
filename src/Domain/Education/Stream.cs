namespace EducationAssistant.Domain.Education;

public sealed class Stream
{
    private Stream() { }

    public int Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public IReadOnlyList<StudentGroup> Groups { get; private set; } = new List<StudentGroup>();

    public static Stream Create(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Stream code is required", nameof(code));

        return new Stream
        {
            Code = code.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
