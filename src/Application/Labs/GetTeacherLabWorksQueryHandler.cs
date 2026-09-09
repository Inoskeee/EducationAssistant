using EducationAssistant.Application.Abstractions;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed class GetTeacherLabWorksQueryHandler
    : IRequestHandler<GetTeacherLabWorksQuery, IReadOnlyList<TeacherLabWorkDto>>
{
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly ILabComponentConfigRepository _componentConfigRepo;

    public GetTeacherLabWorksQueryHandler(
        ILaboratoryWorkRepository labRepo,
        ILabComponentConfigRepository componentConfigRepo)
    {
        _labRepo = labRepo;
        _componentConfigRepo = componentConfigRepo;
    }

    public async Task<IReadOnlyList<TeacherLabWorkDto>> Handle(
        GetTeacherLabWorksQuery request, CancellationToken ct)
    {
        var labs = await _labRepo.GetAllForTeacherAsync(ct);
        if (labs.Count == 0) return Array.Empty<TeacherLabWorkDto>();

        var labIds = labs.Select(l => l.Id).ToList();
        var configs = await _componentConfigRepo.GetByLabIdsAsync(labIds, ct);

        return labs.Select(lab =>
        {
            configs.TryGetValue(lab.Id, out var cfg);
            return new TeacherLabWorkDto(
                lab.Id, lab.Number, lab.Title, lab.Description, lab.IsActive,
                lab.DeadlineUtc, lab.DefaultMaxAttempts, lab.AssignmentFile is not null,
                lab.StreamAssignments
                    .Select(sa => new TeacherLabStreamDto(sa.StreamId, sa.Stream.Code))
                    .ToList(),
                null,
                cfg?.CodeEnabled ?? true,
                cfg?.ReportEnabled ?? true);
        }).ToList();
    }
}
