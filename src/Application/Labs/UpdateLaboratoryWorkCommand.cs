using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record UpdateLaboratoryWorkCommand(
    int LabId,
    string Title,
    string? DescriptionHtml,
    DateTimeOffset? DeadlineUtc,
    int StreamId,
    int DefaultMaxAttempts,
    // null = keep existing file
    byte[]? AssignmentFileContent,
    string? AssignmentFileName,
    string? AssignmentFileContentType,
    long? AssignmentFileSizeBytes,
    string? EvaluationPrompt = null,
    bool CodeEnabled = true,
    bool ReportEnabled = true
) : IRequest<UpdateLaboratoryWorkResult>;

public sealed record UpdateLaboratoryWorkResult(bool Ok, string? Reason);
