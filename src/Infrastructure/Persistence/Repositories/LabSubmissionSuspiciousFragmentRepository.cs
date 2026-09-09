using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class LabSubmissionSuspiciousFragmentRepository : ILabSubmissionSuspiciousFragmentRepository
{
    private readonly EducationAssistantDbContext _db;

    public LabSubmissionSuspiciousFragmentRepository(EducationAssistantDbContext db) => _db = db;

    public async Task<IReadOnlyList<LabSubmissionSuspiciousFragment>> GetBySubmissionIdAsync(
        int submissionId, CancellationToken ct = default)
        => await _db.LabSubmissionSuspiciousFragments
            .AsNoTracking()
            .Where(f => f.LabSubmissionId == submissionId)
            .OrderByDescending(f => f.Confidence)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LabSubmissionSuspiciousFragment>> GetBySubmissionIdsAsync(
        IReadOnlyCollection<int> submissionIds, CancellationToken ct = default)
    {
        if (submissionIds.Count == 0)
            return Array.Empty<LabSubmissionSuspiciousFragment>();

        return await _db.LabSubmissionSuspiciousFragments
            .AsNoTracking()
            .Where(f => submissionIds.Contains(f.LabSubmissionId))
            .OrderByDescending(f => f.Confidence)
            .ToListAsync(ct);
    }

    public async Task DeleteBySubmissionIdAsync(int submissionId, CancellationToken ct = default)
    {
        var existing = await _db.LabSubmissionSuspiciousFragments
            .Where(f => f.LabSubmissionId == submissionId)
            .ToListAsync(ct);
        _db.LabSubmissionSuspiciousFragments.RemoveRange(existing);
    }

    public void AddRange(IEnumerable<LabSubmissionSuspiciousFragment> fragments)
        => _db.LabSubmissionSuspiciousFragments.AddRange(fragments);
}
