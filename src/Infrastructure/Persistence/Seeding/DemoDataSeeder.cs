using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Education;
using EducationAssistant.Domain.Labs;
using EducationAssistant.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AcademicStream = EducationAssistant.Domain.Education.Stream;

namespace EducationAssistant.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only seed: one stream with two groups, an admin, a teacher assigned to both groups,
/// and one student per group. Existing labs (seeded by migrations) are attached to the stream and
/// get a default component config so they can be submitted to immediately.
/// Idempotent: does nothing when any user already exists.
/// </summary>
public sealed class DemoDataSeeder
{
    public const string AdminEmail = "admin@ea.local";
    public const string TeacherEmail = "teacher@ea.local";
    public const string StudentEmail1 = "student1@ea.local";
    public const string StudentEmail2 = "student2@ea.local";

    private readonly EducationAssistantDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly DatabaseOptions _options;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(
        EducationAssistantDbContext db,
        IPasswordHasher hasher,
        IOptions<DatabaseOptions> options,
        ILogger<DemoDataSeeder> logger)
    {
        _db = db;
        _hasher = hasher;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await _db.Users.AnyAsync(ct))
        {
            _logger.LogDebug("Demo seed skipped: users already exist");
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var passwordHash = _hasher.Hash(_options.DemoPassword);

        var stream = AcademicStream.Create("ИВТ-2026");
        _db.Streams.Add(stream);
        await _db.SaveChangesAsync(ct);

        var group1 = StudentGroup.Create(stream.Id, "ИВТ-21");
        var group2 = StudentGroup.Create(stream.Id, "ИВТ-22");
        _db.StudentGroups.AddRange(group1, group2);
        await _db.SaveChangesAsync(ct);

        var admin = User.Create(AdminEmail, passwordHash, "Админ", "Системный", "", UserRole.Administrator, now);
        var teacher = User.Create(TeacherEmail, passwordHash, "Иван", "Преподавателев", "Петрович", UserRole.Teacher, now);
        var student1 = User.Create(StudentEmail1, passwordHash, "Анна", "Студентова", "Сергеевна", UserRole.Student, now, stream.Id, group1.Id);
        var student2 = User.Create(StudentEmail2, passwordHash, "Пётр", "Студентов", "Алексеевич", UserRole.Student, now, stream.Id, group2.Id);
        _db.Users.AddRange(admin, teacher, student1, student2);
        await _db.SaveChangesAsync(ct);

        _db.TeacherStudentGroupAssignments.AddRange(
            TeacherStudentGroupAssignment.Create(teacher.Id, group1.Id, now),
            TeacherStudentGroupAssignment.Create(teacher.Id, group2.Id, now));

        // Attach pre-existing labs (from migrations) to the demo stream and make them submittable.
        var labs = await _db.LaboratoryWorks.Where(l => l.IsActive).ToListAsync(ct);
        var assignedLabIds = await _db.LaboratoryWorkStreamAssignments.Select(a => a.LaboratoryWorkId).ToListAsync(ct);
        var configuredLabIds = await _db.LabComponentConfigs.Select(c => c.LaboratoryWorkId).ToListAsync(ct);
        foreach (var lab in labs)
        {
            if (!assignedLabIds.Contains(lab.Id))
                _db.LaboratoryWorkStreamAssignments.Add(LaboratoryWorkStreamAssignment.Create(lab.Id, stream.Id));
            if (!configuredLabIds.Contains(lab.Id))
                _db.LabComponentConfigs.Add(LabComponentConfig.Create(lab.Id, codeEnabled: true, reportEnabled: true));
        }

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Demo data seeded: stream {Stream}, groups {Group1}/{Group2}, accounts {Admin}, {Teacher}, {Student1}, {Student2} (password from Database:DemoPassword)",
            stream.Code, group1.Code, group2.Code, AdminEmail, TeacherEmail, StudentEmail1, StudentEmail2);
    }
}
