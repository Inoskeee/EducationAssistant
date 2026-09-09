using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILabSubmissionRepository
{
    Task<LabSubmission?> GetByIdWithResultAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<LabSubmission>> GetByStudentLabComponentAsync(int studentUserId, int labId, LabComponentType component, CancellationToken ct = default);

    /// <summary>All submissions (any status) of the given students for active labs, with lab + result loaded. Used by analytics.</summary>
    Task<IReadOnlyList<LabSubmission>> GetAllComponentSubmissionsByStudentsAsync(IReadOnlyCollection<int> studentUserIds, CancellationToken ct = default);
    Task<IReadOnlyList<int>> GetAllProcessingIdsAsync(CancellationToken ct = default);
    Task<int> GetMaxAttemptNumberByComponentAsync(int studentUserId, int labId, LabComponentType component, CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, int>> GetAttemptCountsByComponentAsync(int studentUserId, IReadOnlyList<int> labIds, LabComponentType component, CancellationToken ct = default);
    Task<IReadOnlyList<LabSubmission>> GetAllComponentsByLabAsync(int labId, CancellationToken ct = default);
    void Add(LabSubmission submission);
    void AddResult(LabSubmissionResult result);
}
