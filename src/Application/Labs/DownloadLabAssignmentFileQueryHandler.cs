using EducationAssistant.Application.Abstractions;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed class DownloadLabAssignmentFileQueryHandler
    : IRequestHandler<DownloadLabAssignmentFileQuery, DownloadLabAssignmentFileResult>
{
    private readonly ILaboratoryWorkRepository _labRepo;

    public DownloadLabAssignmentFileQueryHandler(ILaboratoryWorkRepository labRepo) => _labRepo = labRepo;

    public async Task<DownloadLabAssignmentFileResult> Handle(
        DownloadLabAssignmentFileQuery request, CancellationToken ct)
    {
        var lab = await _labRepo.GetByIdWithAssignmentFileAsync(request.LabId, ct);
        if (lab is null)
            return DownloadLabAssignmentFileResult.Fail("lab_not_found");

        if (lab.AssignmentFile is null)
            return DownloadLabAssignmentFileResult.Fail("assignment_file_not_found");

        // Students can only download if the lab is assigned to their stream
        if (request.StudentStreamId.HasValue)
        {
            var isAssigned = await _labRepo.IsStreamAssignedAsync(request.LabId, request.StudentStreamId.Value, ct);
            if (!isAssigned)
                return DownloadLabAssignmentFileResult.Fail("forbidden");
        }

        return DownloadLabAssignmentFileResult.Success(
            lab.AssignmentFile.Content,
            lab.AssignmentFile.ContentType,
            lab.AssignmentFile.FileName);
    }
}
