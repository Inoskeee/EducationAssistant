namespace EducationAssistant.Domain.Labs;

public sealed class LabSubmission
{
    private LabSubmission() { }

    public int Id { get; private set; }
    public int StudentUserId { get; private set; }
    public int LaboratoryWorkId { get; private set; }
    public LabComponentType Component { get; private set; }
    public int AttemptNumber { get; private set; }
    public string OriginalFileName { get; private set; } = string.Empty;
    public string? ContentType { get; private set; }
    public long FileSizeBytes { get; private set; }
    public LabSubmissionStatus Status { get; private set; }
    public string? ErrorMessage { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    // Navigation properties
    public LaboratoryWork? LaboratoryWork { get; private set; }
    public LabSubmissionResult? Result { get; private set; }

    public static LabSubmission Create(
        int studentUserId,
        int laboratoryWorkId,
        int attemptNumber,
        string originalFileName,
        string? contentType,
        long fileSizeBytes,
        LabComponentType component)
    {
        return new LabSubmission
        {
            StudentUserId = studentUserId,
            LaboratoryWorkId = laboratoryWorkId,
            Component = component,
            AttemptNumber = attemptNumber,
            OriginalFileName = originalFileName,
            ContentType = contentType,
            FileSizeBytes = fileSizeBytes,
            Status = LabSubmissionStatus.Processing,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }

    public void Complete(DateTimeOffset completedAt)
    {
        Status = LabSubmissionStatus.Completed;
        CompletedAtUtc = completedAt;
    }

    public void Fail(string errorMessage)
    {
        Status = LabSubmissionStatus.Failed;
        ErrorMessage = errorMessage;
        CompletedAtUtc = DateTimeOffset.UtcNow;
    }
}
