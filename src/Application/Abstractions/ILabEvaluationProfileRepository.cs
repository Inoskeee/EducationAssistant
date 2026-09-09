using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILabEvaluationProfileRepository
{
    Task<LaboratoryWorkEvaluationProfile?> GetByLabIdAsync(int labId, CancellationToken ct = default);
    void Add(LaboratoryWorkEvaluationProfile profile);
}
