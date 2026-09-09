using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILabAnalysisStageCacheRepository
{
    Task<LabAnalysisStageCache?> GetByKeyAsync(string cacheKey, CancellationToken ct = default);
    Task AddAsync(LabAnalysisStageCache entry, CancellationToken ct = default);
}
