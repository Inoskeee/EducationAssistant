using EducationAssistant.Domain.Labs;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record SubmitLabComponentCommand(
    byte[] FileBytes,
    string? MediaType,
    int StudentUserId,
    int LaboratoryWorkId,
    LabComponentType Component,
    string OriginalFileName,
    long FileSizeBytes) : IRequest<SubmitLabComponentResult>;

public sealed record SubmitLabComponentResult(bool Ok, string? Error, int? SubmissionId)
{
    public static SubmitLabComponentResult Accepted(int submissionId) => new(true, null, submissionId);
    public static SubmitLabComponentResult Fail(string error) => new(false, error, null);
}
