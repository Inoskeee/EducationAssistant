using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record CreateLaboratoryWorkCommand(
    string Title,
    string? DescriptionHtml,
    DateTimeOffset? DeadlineUtc,
    int StreamId,
    int DefaultMaxAttempts,
    byte[] AssignmentFileContent,
    string AssignmentFileName,
    string AssignmentFileContentType,
    long AssignmentFileSizeBytes,
    string? EvaluationPrompt = null,
    bool CodeEnabled = true,
    bool ReportEnabled = true) : IRequest<CreateLaboratoryWorkResult>;

public sealed record CreateLaboratoryWorkResult(bool Ok, string? Reason, int? LabId)
{
    public static CreateLaboratoryWorkResult Success(int labId) => new(true, null, labId);
    public static CreateLaboratoryWorkResult Fail(string reason) => new(false, reason, null);
}
