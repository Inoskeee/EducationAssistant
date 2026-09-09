using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record GetComponentSubmissionsQuery(int StudentUserId, int LabId, LabComponentType Component)
    : IRequest<IReadOnlyList<ComponentSubmissionDto>>;

public sealed record ComponentSubmissionDto(
    int Id,
    string Component,
    int AttemptNumber,
    string OriginalFileName,
    long FileSizeBytes,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? ReviewStatus,
    int? IssuesHigh,
    int? IssuesMedium,
    int? IssuesLow,
    int? RecommendationsTotal);

public sealed class GetComponentSubmissionsQueryHandler
    : IRequestHandler<GetComponentSubmissionsQuery, IReadOnlyList<ComponentSubmissionDto>>
{
    private readonly ILabSubmissionRepository _submissions;

    public GetComponentSubmissionsQueryHandler(ILabSubmissionRepository submissions)
        => _submissions = submissions;

    public async Task<IReadOnlyList<ComponentSubmissionDto>> Handle(
        GetComponentSubmissionsQuery request, CancellationToken ct)
    {
        var subs = await _submissions.GetByStudentLabComponentAsync(
            request.StudentUserId, request.LabId, request.Component, ct);

        return subs.Select(s => new ComponentSubmissionDto(
            s.Id, s.Component.ToString(), s.AttemptNumber, s.OriginalFileName,
            s.FileSizeBytes, s.Status.ToString(), s.CreatedAtUtc, s.CompletedAtUtc,
            s.Result?.ReviewStatus,
            s.Result?.IssuesHigh,
            s.Result?.IssuesMedium,
            s.Result?.IssuesLow,
            s.Result?.RecommendationsTotal)).ToList();
    }
}
