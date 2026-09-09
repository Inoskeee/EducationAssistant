using EducationAssistant.Application.Abstractions;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record GetLabForTeacherQuery(int LabId) : IRequest<TeacherLabWorkDto?>;

public sealed class GetLabForTeacherQueryHandler
    : IRequestHandler<GetLabForTeacherQuery, TeacherLabWorkDto?>
{
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly ILabEvaluationProfileRepository _profileRepo;
    private readonly ILabComponentConfigRepository _componentConfigRepo;

    public GetLabForTeacherQueryHandler(
        ILaboratoryWorkRepository labRepo,
        ILabEvaluationProfileRepository profileRepo,
        ILabComponentConfigRepository componentConfigRepo)
    {
        _labRepo = labRepo;
        _profileRepo = profileRepo;
        _componentConfigRepo = componentConfigRepo;
    }

    public async Task<TeacherLabWorkDto?> Handle(GetLabForTeacherQuery request, CancellationToken ct)
    {
        var lab = await _labRepo.GetByIdForTeacherAsync(request.LabId, ct);
        if (lab is null) return null;

        var profile = await _profileRepo.GetByLabIdAsync(request.LabId, ct);
        var cfg = await _componentConfigRepo.GetByLabIdAsync(request.LabId, ct);

        return new TeacherLabWorkDto(
            lab.Id, lab.Number, lab.Title, lab.Description, lab.IsActive, lab.DeadlineUtc,
            lab.DefaultMaxAttempts, lab.AssignmentFile is not null,
            lab.StreamAssignments
                .Select(sa => new TeacherLabStreamDto(sa.StreamId, sa.Stream.Code))
                .ToList(),
            profile?.TeacherPrompt,
            cfg?.CodeEnabled ?? true,
            cfg?.ReportEnabled ?? true);
    }
}
