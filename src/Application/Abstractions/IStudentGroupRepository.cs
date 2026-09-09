using EducationAssistant.Domain.Education;

namespace EducationAssistant.Application.Abstractions;

public interface IStudentGroupRepository
{
    Task<StudentGroup?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<bool> AnyByCodeInStreamAsync(int streamId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<StudentGroup>> GetByStreamIdAsync(int streamId, CancellationToken ct = default);
    void Add(StudentGroup group);
}
