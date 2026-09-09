using EducationAssistant.Application.Abstractions;
using MediatR;

namespace EducationAssistant.Application.Analytics.Teacher;

public sealed record GetTeacherGroupsQuery(int TeacherUserId) : IRequest<IReadOnlyList<TeacherGroupDto>>;

public sealed record TeacherGroupDto(
    int GroupId,
    string GroupCode,
    int StreamId,
    string StreamCode,
    int StudentsCount);
