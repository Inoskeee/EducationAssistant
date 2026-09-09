using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

internal sealed class LabAnalysisFinalCacheRepository : ILabAnalysisFinalCacheRepository
{
    private readonly EducationAssistantDbContext _db;
    public LabAnalysisFinalCacheRepository(EducationAssistantDbContext db) => _db = db;

    public Task<LabAnalysisFinalCache?> GetByKeyAsync(string cacheKey, CancellationToken ct = default)
        => _db.LabAnalysisFinalCaches
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.CacheKey == cacheKey, ct);

    public async Task AddAsync(LabAnalysisFinalCache entry, CancellationToken ct = default)
    {
        _db.LabAnalysisFinalCaches.Add(entry);
        await _db.SaveChangesAsync(ct);
    }
}
