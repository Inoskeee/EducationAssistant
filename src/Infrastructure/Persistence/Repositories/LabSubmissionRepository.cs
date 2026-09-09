using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class LabSubmissionRepository : ILabSubmissionRepository
{
    private readonly EducationAssistantDbContext _db;

    public LabSubmissionRepository(EducationAssistantDbContext db) => _db = db;

    public Task<LabSubmission?> GetByIdWithResultAsync(int id, CancellationToken ct = default)
        => _db.LabSubmissions
            .Include(x => x.Result)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<LabSubmission>> GetByStudentLabComponentAsync(
        int studentUserId, int labId, LabComponentType component, CancellationToken ct = default)
        => await _db.LabSubmissions
            .AsNoTracking()
            .Where(x => x.StudentUserId == studentUserId && x.LaboratoryWorkId == labId && x.Component == component)
            .Include(x => x.Result)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LabSubmission>> GetAllComponentSubmissionsByStudentsAsync(
        IReadOnlyCollection<int> studentUserIds, CancellationToken ct = default)
        => await _db.LabSubmissions
            .AsNoTracking()
            .Where(x => studentUserIds.Contains(x.StudentUserId) && x.LaboratoryWork!.IsActive)
            .Include(x => x.LaboratoryWork)
            .Include(x => x.Result)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<int>> GetAllProcessingIdsAsync(CancellationToken ct = default)
        => await _db.LabSubmissions
            .AsNoTracking()
            .Where(x => x.Status == LabSubmissionStatus.Processing)
            .Select(x => x.Id)
            .ToListAsync(ct);

    public async Task<int> GetMaxAttemptNumberByComponentAsync(
        int studentUserId, int labId, LabComponentType component, CancellationToken ct = default)
    {
        var max = await _db.LabSubmissions
            .Where(x => x.StudentUserId == studentUserId && x.LaboratoryWorkId == labId && x.Component == component)
            .MaxAsync(x => (int?)x.AttemptNumber, ct);
        return max ?? 0;
    }

    public async Task<IReadOnlyDictionary<int, int>> GetAttemptCountsByComponentAsync(
        int studentUserId, IReadOnlyList<int> labIds, LabComponentType component, CancellationToken ct = default)
    {
        var rows = await _db.LabSubmissions
            .AsNoTracking()
            .Where(x => x.StudentUserId == studentUserId
                        && labIds.Contains(x.LaboratoryWorkId)
                        && x.Component == component)
            .GroupBy(x => x.LaboratoryWorkId)
            .Select(g => new { LabId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return rows.ToDictionary(x => x.LabId, x => x.Count);
    }

    public async Task<IReadOnlyList<LabSubmission>> GetAllComponentsByLabAsync(int labId, CancellationToken ct = default)
        => await _db.LabSubmissions
            .AsNoTracking()
            .Where(x => x.LaboratoryWorkId == labId)
            .Include(x => x.Result)
            .OrderBy(x => x.StudentUserId)
            .ThenBy(x => x.Component)
            .ThenBy(x => x.AttemptNumber)
            .ToListAsync(ct);

    public void Add(LabSubmission submission) => _db.LabSubmissions.Add(submission);

    public void AddResult(LabSubmissionResult result) => _db.LabSubmissionResults.Add(result);
}
