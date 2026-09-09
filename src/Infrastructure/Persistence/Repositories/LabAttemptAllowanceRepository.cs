using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class LabAttemptAllowanceRepository : ILabAttemptAllowanceRepository
{
    private readonly EducationAssistantDbContext _db;

    public LabAttemptAllowanceRepository(EducationAssistantDbContext db) => _db = db;

    public Task<LabAttemptAllowance?> GetByLabAndStudentAsync(
        int labId, int studentUserId, CancellationToken ct = default)
        => _db.LabAttemptAllowances
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.LaboratoryWorkId == labId && x.StudentUserId == studentUserId, ct);

    public async Task<IReadOnlyDictionary<int, int>> GetExtraAttemptsByLabsAndStudentAsync(
        IReadOnlyList<int> labIds, int studentUserId, CancellationToken ct = default)
    {
        var rows = await _db.LabAttemptAllowances
            .AsNoTracking()
            .Where(x => labIds.Contains(x.LaboratoryWorkId) && x.StudentUserId == studentUserId)
            .Select(x => new { x.LaboratoryWorkId, x.ExtraAttempts })
            .ToListAsync(ct);

        return rows.ToDictionary(x => x.LaboratoryWorkId, x => x.ExtraAttempts);
    }

    public void Add(LabAttemptAllowance allowance) => _db.LabAttemptAllowances.Add(allowance);
}
