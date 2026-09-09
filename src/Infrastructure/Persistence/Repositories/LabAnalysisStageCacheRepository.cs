using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

internal sealed class LabAnalysisStageCacheRepository : ILabAnalysisStageCacheRepository
{
    private readonly EducationAssistantDbContext _db;
    public LabAnalysisStageCacheRepository(EducationAssistantDbContext db) => _db = db;

    public Task<LabAnalysisStageCache?> GetByKeyAsync(string cacheKey, CancellationToken ct = default)
        => _db.LabAnalysisStageCaches
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.CacheKey == cacheKey, ct);

    public async Task AddAsync(LabAnalysisStageCache entry, CancellationToken ct = default)
    {
        _db.LabAnalysisStageCaches.Add(entry);
        await _db.SaveChangesAsync(ct);
    }
}
