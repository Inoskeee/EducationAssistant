using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly EducationAssistantDbContext _db;

    public UserRepository(EducationAssistantDbContext db) => _db = db;

    public async Task<User?> FindByEmailAsync(string email, CancellationToken ct)
        => await _db.Users
            .AsNoTracking()
            .Include(u => u.Stream)
            .Include(u => u.StudentGroup)
            .FirstOrDefaultAsync(x => x.Email == email, ct);

    public async Task<bool> AnyByEmailAsync(string email, CancellationToken ct)
        => await _db.Users.AsNoTracking().AnyAsync(x => x.Email == email, ct);

    public async Task<IReadOnlyList<User>> GetByIdsAsync(IReadOnlyList<int> ids, CancellationToken ct)
        => await _db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync(ct);

    public void Add(User user) => _db.Users.Add(user);
}
