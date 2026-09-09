using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILabAttemptAllowanceRepository
{
    Task<LabAttemptAllowance?> GetByLabAndStudentAsync(int labId, int studentUserId, CancellationToken ct = default);

    /// <summary>Returns extra attempts per labId for a student. Missing entries = 0 extra.</summary>
    Task<IReadOnlyDictionary<int, int>> GetExtraAttemptsByLabsAndStudentAsync(
        IReadOnlyList<int> labIds, int studentUserId, CancellationToken ct = default);

    void Add(LabAttemptAllowance allowance);
}
