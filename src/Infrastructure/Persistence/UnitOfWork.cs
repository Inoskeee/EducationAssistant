using System.Data;
using EducationAssistant.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace EducationAssistant.Infrastructure.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly EducationAssistantDbContext _db;

    public UnitOfWork(EducationAssistantDbContext db) => _db = db;

    public Task<int> SaveChangesAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);

    public async Task ExecuteInSerializableTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await action(ct);
        await tx.CommitAsync(ct);
    }
}
