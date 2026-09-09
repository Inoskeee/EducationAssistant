using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record GetComponentSubmissionDetailQuery(int SubmissionId, int? StudentUserId)
    : IRequest<LabSubmission?>;

public sealed class GetComponentSubmissionDetailQueryHandler
    : IRequestHandler<GetComponentSubmissionDetailQuery, LabSubmission?>
{
    private readonly ILabSubmissionRepository _submissions;

    public GetComponentSubmissionDetailQueryHandler(ILabSubmissionRepository submissions)
        => _submissions = submissions;

    public async Task<LabSubmission?> Handle(
        GetComponentSubmissionDetailQuery request, CancellationToken ct)
    {
        var submission = await _submissions.GetByIdWithResultAsync(request.SubmissionId, ct);
        if (submission is null) return null;

        if (request.StudentUserId.HasValue && submission.StudentUserId != request.StudentUserId.Value)
            return null;

        return submission;
    }
}
