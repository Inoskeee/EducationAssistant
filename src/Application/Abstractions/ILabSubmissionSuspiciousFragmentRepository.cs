using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILabSubmissionSuspiciousFragmentRepository
{
    Task<IReadOnlyList<LabSubmissionSuspiciousFragment>> GetBySubmissionIdAsync(int submissionId, CancellationToken ct = default);
    Task<IReadOnlyList<LabSubmissionSuspiciousFragment>> GetBySubmissionIdsAsync(IReadOnlyCollection<int> submissionIds, CancellationToken ct = default);
    Task DeleteBySubmissionIdAsync(int submissionId, CancellationToken ct = default);
    void AddRange(IEnumerable<LabSubmissionSuspiciousFragment> fragments);
}
