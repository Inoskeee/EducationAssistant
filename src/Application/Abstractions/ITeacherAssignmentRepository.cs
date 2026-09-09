namespace EducationAssistant.Application.Abstractions;

public sealed record TeacherGroupInfo(
    int GroupId,
    string GroupCode,
    int StreamId,
    string StreamCode,
    int StudentsCount);

public sealed record TeacherStudentInfo(
    int StudentId,
    string FullName,
    string Email);

public interface ITeacherAssignmentRepository
{
    Task<bool> IsTeacherAssignedToGroupAsync(int teacherUserId, int groupId, CancellationToken ct = default);
    Task<bool> IsTeacherAssignedToStudentAsync(int teacherUserId, int studentUserId, CancellationToken ct = default);
    Task<IReadOnlyList<TeacherGroupInfo>> GetGroupsByTeacherAsync(int teacherUserId, CancellationToken ct = default);
    Task<IReadOnlyList<TeacherStudentInfo>> GetStudentsByGroupAsync(int groupId, CancellationToken ct = default);
}
