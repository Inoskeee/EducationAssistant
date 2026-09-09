using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class LabEvaluationProfileRepository : ILabEvaluationProfileRepository
{
    private readonly EducationAssistantDbContext _db;

    public LabEvaluationProfileRepository(EducationAssistantDbContext db) => _db = db;

    public Task<LaboratoryWorkEvaluationProfile?> GetByLabIdAsync(int labId, CancellationToken ct = default)
        => _db.LaboratoryWorkEvaluationProfiles
            .FirstOrDefaultAsync(x => x.LaboratoryWorkId == labId, ct);

    public void Add(LaboratoryWorkEvaluationProfile profile)
        => _db.LaboratoryWorkEvaluationProfiles.Add(profile);
}
