using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;
using EducationAssistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class LabSubmissionFileRepository : ILabSubmissionFileRepository
{
    private readonly EducationAssistantDbContext _db;

    public LabSubmissionFileRepository(EducationAssistantDbContext db) => _db = db;

    public Task<LabSubmissionFile?> GetBySubmissionIdAsync(int submissionId, CancellationToken ct = default)
        => _db.LabSubmissionFiles.FirstOrDefaultAsync(f => f.LabSubmissionId == submissionId, ct);

    public void Add(LabSubmissionFile file) => _db.LabSubmissionFiles.Add(file);
}
