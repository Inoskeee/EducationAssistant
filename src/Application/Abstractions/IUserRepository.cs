using EducationAssistant.Domain.Users;

namespace EducationAssistant.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string email, CancellationToken ct);
    Task<bool> AnyByEmailAsync(string email, CancellationToken ct);
    Task<IReadOnlyList<User>> GetByIdsAsync(IReadOnlyList<int> ids, CancellationToken ct);
    void Add(User user);
}
