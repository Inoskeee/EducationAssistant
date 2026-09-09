using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Education;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class StudentGroupRepository : IStudentGroupRepository
{
    private readonly EducationAssistantDbContext _db;

    public StudentGroupRepository(EducationAssistantDbContext db) => _db = db;

    public async Task<StudentGroup?> GetByIdAsync(int id, CancellationToken ct)
        => await _db.StudentGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<bool> AnyByCodeInStreamAsync(int streamId, string code, CancellationToken ct)
        => await _db.StudentGroups.AsNoTracking().AnyAsync(x => x.StreamId == streamId && x.Code == code, ct);

    public async Task<IReadOnlyList<StudentGroup>> GetByStreamIdAsync(int streamId, CancellationToken ct)
        => await _db.StudentGroups
            .AsNoTracking()
            .Where(x => x.StreamId == streamId)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);

    public void Add(StudentGroup group) => _db.StudentGroups.Add(group);
}
