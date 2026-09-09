using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class LaboratoryWorkRepository : ILaboratoryWorkRepository
{
    private readonly EducationAssistantDbContext _db;

    public LaboratoryWorkRepository(EducationAssistantDbContext db) => _db = db;

    public Task<LaboratoryWork?> GetByIdAsync(int id, CancellationToken ct = default)
        => _db.LaboratoryWorks
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<LaboratoryWork?> GetByIdWithAssignmentFileAsync(int id, CancellationToken ct = default)
        => _db.LaboratoryWorks
            .AsNoTracking()
            .Include(x => x.AssignmentFile)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<LaboratoryWork?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default)
        => _db.LaboratoryWorks              // no AsNoTracking — tracked for update
            .Include(x => x.StreamAssignments)
            .Include(x => x.AssignmentFile)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<LaboratoryWork?> GetByIdForTeacherAsync(int id, CancellationToken ct = default)
        => _db.LaboratoryWorks
            .AsNoTracking()
            .Include(x => x.StreamAssignments)
                .ThenInclude(sa => sa.Stream)
            .Include(x => x.AssignmentFile)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<LaboratoryWork>> GetAllActiveAsync(CancellationToken ct = default)
        => await _db.LaboratoryWorks
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Include(x => x.AssignmentFile)
            .OrderBy(x => x.Number)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LaboratoryWork>> GetAllActiveByStreamAsync(int streamId, CancellationToken ct = default)
        => await _db.LaboratoryWorks
            .AsNoTracking()
            .Where(x => x.IsActive && x.StreamAssignments.Any(sa => sa.StreamId == streamId))
            .Include(x => x.AssignmentFile)
            .OrderBy(x => x.Number)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LaboratoryWork>> GetAllForTeacherAsync(CancellationToken ct = default)
        => await _db.LaboratoryWorks
            .AsNoTracking()
            .Include(x => x.StreamAssignments)
                .ThenInclude(sa => sa.Stream)
            .Include(x => x.AssignmentFile)
            .OrderBy(x => x.Number)
            .ToListAsync(ct);

    public Task<bool> IsStreamAssignedAsync(int labId, int streamId, CancellationToken ct = default)
        => _db.LaboratoryWorkStreamAssignments
            .AsNoTracking()
            .AnyAsync(x => x.LaboratoryWorkId == labId && x.StreamId == streamId, ct);

    public async Task<int> GetNextNumberAsync(CancellationToken ct = default)
    {
        var max = await _db.LaboratoryWorks.MaxAsync(x => (int?)x.Number, ct);
        return (max ?? 0) + 1;
    }

    public void Add(LaboratoryWork lab) => _db.LaboratoryWorks.Add(lab);

    public void AddStreamAssignment(LaboratoryWorkStreamAssignment assignment)
        => _db.LaboratoryWorkStreamAssignments.Add(assignment);

    public void AddAssignmentFile(LaboratoryWorkAssignmentFile file)
        => _db.LaboratoryWorkAssignmentFiles.Add(file);

    public void RemoveStreamAssignments(IEnumerable<LaboratoryWorkStreamAssignment> assignments)
        => _db.LaboratoryWorkStreamAssignments.RemoveRange(assignments);
}
