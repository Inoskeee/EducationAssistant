using MediatR;

namespace EducationAssistant.Application.Analytics.Teacher;

public sealed record GetTeacherGroupStudentsQuery(int TeacherUserId, int GroupId)
    : IRequest<GetTeacherGroupStudentsResult>;

public sealed record GetTeacherGroupStudentsResult(
    bool Forbidden,
    IReadOnlyList<TeacherStudentListItemDto> Students);

public sealed record TeacherStudentListItemDto(
    int StudentId,
    string FullName,
    string Email);
