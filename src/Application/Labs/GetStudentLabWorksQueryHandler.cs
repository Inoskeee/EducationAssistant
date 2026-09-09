using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed class GetStudentLabWorksQueryHandler
    : IRequestHandler<GetStudentLabWorksQuery, IReadOnlyList<StudentLabWorkDto>>
{
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly ILabSubmissionRepository _submissions;
    private readonly ILabAttemptAllowanceRepository _allowances;
    private readonly ILabComponentConfigRepository _componentConfigRepo;

    public GetStudentLabWorksQueryHandler(
        ILaboratoryWorkRepository labRepo,
        ILabSubmissionRepository submissions,
        ILabAttemptAllowanceRepository allowances,
        ILabComponentConfigRepository componentConfigRepo)
    {
        _labRepo = labRepo;
        _submissions = submissions;
        _allowances = allowances;
        _componentConfigRepo = componentConfigRepo;
    }

    public async Task<IReadOnlyList<StudentLabWorkDto>> Handle(
        GetStudentLabWorksQuery request, CancellationToken ct)
    {
        var labs = await _labRepo.GetAllActiveByStreamAsync(request.StreamId, ct);
        if (labs.Count == 0) return Array.Empty<StudentLabWorkDto>();

        var labIds = labs.Select(l => l.Id).ToList();

        var allowanceMap = await _allowances.GetExtraAttemptsByLabsAndStudentAsync(labIds, request.StudentUserId, ct);
        var configs = await _componentConfigRepo.GetByLabIdsAsync(labIds, ct);
        var codeAttempts = await _submissions.GetAttemptCountsByComponentAsync(
            request.StudentUserId, labIds, LabComponentType.Code, ct);
        var reportAttempts = await _submissions.GetAttemptCountsByComponentAsync(
            request.StudentUserId, labIds, LabComponentType.Report, ct);

        return labs.Select(lab =>
        {
            var extra = allowanceMap.TryGetValue(lab.Id, out var e) ? e : 0;
            var allowed = lab.DefaultMaxAttempts + extra;
            var codeUsed = codeAttempts.TryGetValue(lab.Id, out var cu) ? cu : 0;
            var reportUsed = reportAttempts.TryGetValue(lab.Id, out var ru) ? ru : 0;

            configs.TryGetValue(lab.Id, out var cfg);
            var codeEnabled = cfg?.CodeEnabled ?? true;
            var reportEnabled = cfg?.ReportEnabled ?? true;

            var totalUsed = Math.Max(
                codeEnabled ? codeUsed : 0,
                reportEnabled ? reportUsed : 0);
            var remaining = Math.Max(0, allowed - totalUsed);
            var canSubmit = (codeEnabled && codeUsed < allowed) || (reportEnabled && reportUsed < allowed);

            return new StudentLabWorkDto(
                lab.Id, lab.Number, lab.Title, lab.Description,
                lab.IsActive, lab.DeadlineUtc, lab.DefaultMaxAttempts,
                lab.AssignmentFile is not null,
                totalUsed, allowed, remaining, canSubmit,
                codeEnabled, reportEnabled,
                codeUsed, reportUsed);
        }).ToList();
    }
}
