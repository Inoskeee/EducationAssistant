using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class LabComponentConfigRepository : ILabComponentConfigRepository
{
    private readonly EducationAssistantDbContext _db;

    public LabComponentConfigRepository(EducationAssistantDbContext db) => _db = db;

    public Task<LabComponentConfig?> GetByLabIdAsync(int labId, CancellationToken ct = default)
        => _db.LabComponentConfigs.FirstOrDefaultAsync(x => x.LaboratoryWorkId == labId, ct);

    public async Task<IReadOnlyDictionary<int, LabComponentConfig>> GetByLabIdsAsync(
        IReadOnlyList<int> labIds, CancellationToken ct = default)
    {
        var configs = await _db.LabComponentConfigs
            .AsNoTracking()
            .Where(x => labIds.Contains(x.LaboratoryWorkId))
            .ToListAsync(ct);
        return configs.ToDictionary(x => x.LaboratoryWorkId);
    }

    public void Add(LabComponentConfig config) => _db.LabComponentConfigs.Add(config);
}
