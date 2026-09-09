using EducationAssistant.Application.Abstractions;
using MediatR;

namespace EducationAssistant.Application.Analytics.Teacher;

public sealed class GetTeacherGroupsQueryHandler : IRequestHandler<GetTeacherGroupsQuery, IReadOnlyList<TeacherGroupDto>>
{
    private readonly ITeacherAssignmentRepository _assignments;

    public GetTeacherGroupsQueryHandler(ITeacherAssignmentRepository assignments)
        => _assignments = assignments;

    public async Task<IReadOnlyList<TeacherGroupDto>> Handle(GetTeacherGroupsQuery request, CancellationToken ct)
    {
        var groups = await _assignments.GetGroupsByTeacherAsync(request.TeacherUserId, ct);

        return groups
            .Select(g => new TeacherGroupDto(g.GroupId, g.GroupCode, g.StreamId, g.StreamCode, g.StudentsCount))
            .ToList();
    }
}
