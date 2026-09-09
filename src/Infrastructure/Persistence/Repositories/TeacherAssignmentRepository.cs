using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class TeacherAssignmentRepository : ITeacherAssignmentRepository
{
    private readonly EducationAssistantDbContext _db;

    public TeacherAssignmentRepository(EducationAssistantDbContext db) => _db = db;

    public async Task<bool> IsTeacherAssignedToGroupAsync(int teacherUserId, int groupId, CancellationToken ct = default)
        => await _db.TeacherStudentGroupAssignments
            .AsNoTracking()
            .AnyAsync(a => a.TeacherUserId == teacherUserId && a.StudentGroupId == groupId, ct);

    public async Task<bool> IsTeacherAssignedToStudentAsync(int teacherUserId, int studentUserId, CancellationToken ct = default)
        => await _db.TeacherStudentGroupAssignments
            .AsNoTracking()
            .Where(a => a.TeacherUserId == teacherUserId)
            .Join(_db.Users.Where(u => u.Id == studentUserId),
                a => a.StudentGroupId,
                u => u.StudentGroupId,
                (a, u) => a.StudentGroupId)
            .AnyAsync(ct);

    public async Task<IReadOnlyList<TeacherGroupInfo>> GetGroupsByTeacherAsync(int teacherUserId, CancellationToken ct = default)
    {
        var result = await _db.TeacherStudentGroupAssignments
            .AsNoTracking()
            .Where(a => a.TeacherUserId == teacherUserId)
            .Join(_db.StudentGroups,
                a => a.StudentGroupId,
                g => g.Id,
                (a, g) => new { Assignment = a, Group = g })
            .Join(_db.Streams,
                ag => ag.Group.StreamId,
                s => s.Id,
                (ag, s) => new { ag.Group, Stream = s })
            .Select(x => new
            {
                x.Group.Id,
                GroupCode = x.Group.Code,
                x.Group.StreamId,
                StreamCode = x.Stream.Code,
                StudentsCount = _db.Users.Count(u =>
                    u.StudentGroupId == x.Group.Id && u.Role == UserRole.Student),
            })
            .ToListAsync(ct);

        return result
            .Select(x => new TeacherGroupInfo(x.Id, x.GroupCode, x.StreamId, x.StreamCode, x.StudentsCount))
            .ToList();
    }

    public async Task<IReadOnlyList<TeacherStudentInfo>> GetStudentsByGroupAsync(int groupId, CancellationToken ct = default)
    {
        var students = await _db.Users
            .AsNoTracking()
            .Where(u => u.StudentGroupId == groupId && u.Role == UserRole.Student)
            .OrderBy(u => u.Surname)
            .ThenBy(u => u.Name)
            .ThenBy(u => u.Patronymic)
            .Select(u => new TeacherStudentInfo(
                u.Id,
                (u.Surname + " " + u.Name + " " + u.Patronymic).Trim(),
                u.Email))
            .ToListAsync(ct);

        return students;
    }
}
