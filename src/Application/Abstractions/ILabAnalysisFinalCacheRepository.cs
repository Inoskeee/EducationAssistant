using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILabAnalysisFinalCacheRepository
{
    Task<LabAnalysisFinalCache?> GetByKeyAsync(string cacheKey, CancellationToken ct = default);
    Task AddAsync(LabAnalysisFinalCache entry, CancellationToken ct = default);
}
