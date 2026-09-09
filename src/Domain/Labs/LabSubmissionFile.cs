namespace EducationAssistant.Domain.Labs;

public sealed class LabSubmissionFile
{
    private LabSubmissionFile() { }

    public int Id { get; private set; }
    public int LabSubmissionId { get; private set; }
    public byte[] Content { get; private set; } = Array.Empty<byte>();

    // Navigation property
    public LabSubmission Submission { get; private set; } = null!;

    public static LabSubmissionFile Create(int submissionId, byte[] content)
    {
        return new LabSubmissionFile
        {
            LabSubmissionId = submissionId,
            Content = content,
        };
    }
}
