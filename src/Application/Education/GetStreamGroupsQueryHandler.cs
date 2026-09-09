using EducationAssistant.Application.Abstractions;
using MediatR;

namespace EducationAssistant.Application.Education;

public sealed class GetStreamGroupsQueryHandler : IRequestHandler<GetStreamGroupsQuery, IReadOnlyList<StudentGroupDto>>
{
    private readonly IStudentGroupRepository _groups;

    public GetStreamGroupsQueryHandler(IStudentGroupRepository groups) => _groups = groups;

    public async Task<IReadOnlyList<StudentGroupDto>> Handle(GetStreamGroupsQuery request, CancellationToken ct)
    {
        var groups = await _groups.GetByStreamIdAsync(request.StreamId, ct);
        return groups
            .Select(g => new StudentGroupDto(g.Id, g.Code, g.StreamId, g.IsActive))
            .ToList();
    }
}
