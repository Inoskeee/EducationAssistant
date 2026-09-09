using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record DownloadLabAssignmentFileQuery(
    int LabId,
    int? StudentUserId,
    int? StudentStreamId) : IRequest<DownloadLabAssignmentFileResult>;

public sealed record DownloadLabAssignmentFileResult(
    bool Ok,
    string? Reason,
    byte[]? Content,
    string? ContentType,
    string? FileName)
{
    public static DownloadLabAssignmentFileResult Success(byte[] content, string contentType, string fileName)
        => new(true, null, content, contentType, fileName);

    public static DownloadLabAssignmentFileResult Fail(string reason)
        => new(false, reason, null, null, null);
}
