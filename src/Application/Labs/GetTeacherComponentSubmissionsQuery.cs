using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Users;
using MediatR;

namespace EducationAssistant.Application.Labs;

public sealed record GetTeacherComponentSubmissionsQuery(int LabId, UserRole RequesterRole)
    : IRequest<IReadOnlyList<TeacherComponentSubmissionRowDto>?>;

public sealed record TeacherComponentSubmissionRowDto(
    int SubmissionId,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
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
    int? IssuesLow);

public sealed class GetTeacherComponentSubmissionsQueryHandler
    : IRequestHandler<GetTeacherComponentSubmissionsQuery, IReadOnlyList<TeacherComponentSubmissionRowDto>?>
{
    private readonly ILabSubmissionRepository _submissions;
    private readonly IUserRepository _users;

    public GetTeacherComponentSubmissionsQueryHandler(
        ILabSubmissionRepository submissions,
        IUserRepository users)
    {
        _submissions = submissions;
        _users = users;
    }

    public async Task<IReadOnlyList<TeacherComponentSubmissionRowDto>?> Handle(
        GetTeacherComponentSubmissionsQuery request, CancellationToken ct)
    {
        if (request.RequesterRole is not (UserRole.Teacher or UserRole.Administrator))
            return null;

        var submissions = await _submissions.GetAllComponentsByLabAsync(request.LabId, ct);
        var studentIds = submissions.Select(s => s.StudentUserId).Distinct().ToList();
        var students = await _users.GetByIdsAsync(studentIds, ct);
        var studentMap = students.ToDictionary(u => u.Id);

        return submissions
            .Select(s =>
            {
                studentMap.TryGetValue(s.StudentUserId, out var student);
                var name = student is null
                    ? $"Студент #{s.StudentUserId}"
                    : $"{student.Surname} {student.Name} {student.Patronymic}".Trim();
                return new TeacherComponentSubmissionRowDto(
                    s.Id, s.StudentUserId, name, student?.Email ?? string.Empty,
                    s.Component.ToString(), s.AttemptNumber, s.OriginalFileName, s.FileSizeBytes,
                    s.Status.ToString(), s.CreatedAtUtc, s.CompletedAtUtc,
                    s.Result?.ReviewStatus,
                    s.Result?.IssuesHigh,
                    s.Result?.IssuesMedium,
                    s.Result?.IssuesLow);
            })
            .ToList();
    }
}
