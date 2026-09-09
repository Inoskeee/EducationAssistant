using EducationAssistant.Application.Abstractions;
using MediatR;

namespace EducationAssistant.Application.Analytics.Teacher;

public sealed class GetTeacherGroupStudentsQueryHandler
    : IRequestHandler<GetTeacherGroupStudentsQuery, GetTeacherGroupStudentsResult>
{
    private readonly ITeacherAssignmentRepository _assignments;

    public GetTeacherGroupStudentsQueryHandler(ITeacherAssignmentRepository assignments)
        => _assignments = assignments;

    public async Task<GetTeacherGroupStudentsResult> Handle(GetTeacherGroupStudentsQuery request, CancellationToken ct)
    {
        var hasAccess = await _assignments.IsTeacherAssignedToGroupAsync(request.TeacherUserId, request.GroupId, ct);
        if (!hasAccess)
            return new GetTeacherGroupStudentsResult(Forbidden: true, Students: Array.Empty<TeacherStudentListItemDto>());

        var students = await _assignments.GetStudentsByGroupAsync(request.GroupId, ct);

        var dtos = students
            .Select(s => new TeacherStudentListItemDto(s.StudentId, s.FullName, s.Email))
            .ToList();

        return new GetTeacherGroupStudentsResult(Forbidden: false, Students: dtos);
    }
}
