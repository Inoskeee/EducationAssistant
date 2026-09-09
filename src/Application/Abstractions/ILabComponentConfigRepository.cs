using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILabComponentConfigRepository
{
    Task<LabComponentConfig?> GetByLabIdAsync(int labId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, LabComponentConfig>> GetByLabIdsAsync(IReadOnlyList<int> labIds, CancellationToken ct = default);
    void Add(LabComponentConfig config);
}
