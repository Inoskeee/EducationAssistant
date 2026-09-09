using EducationAssistant.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using AcademicStream = EducationAssistant.Domain.Education.Stream;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class StreamRepository : IStreamRepository
{
    private readonly EducationAssistantDbContext _db;

    public StreamRepository(EducationAssistantDbContext db) => _db = db;

    public async Task<AcademicStream?> GetByIdAsync(int id, CancellationToken ct)
        => await _db.Streams.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<bool> AnyByCodeAsync(string code, CancellationToken ct)
        => await _db.Streams.AsNoTracking().AnyAsync(x => x.Code == code, ct);

    public async Task<IReadOnlyList<AcademicStream>> GetAllActiveWithGroupsAsync(CancellationToken ct)
        => await _db.Streams
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Include(x => x.Groups)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);

    public void Add(AcademicStream stream) => _db.Streams.Add(stream);
}
