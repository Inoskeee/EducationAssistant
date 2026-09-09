using AcademicStream = EducationAssistant.Domain.Education.Stream;

namespace EducationAssistant.Application.Abstractions;

public interface IStreamRepository
{
    Task<AcademicStream?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<bool> AnyByCodeAsync(string code, CancellationToken ct = default);
    Task<IReadOnlyList<AcademicStream>> GetAllActiveWithGroupsAsync(CancellationToken ct = default);
    void Add(AcademicStream stream);
}
