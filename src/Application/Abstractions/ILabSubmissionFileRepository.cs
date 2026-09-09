using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILabSubmissionFileRepository
{
    Task<LabSubmissionFile?> GetBySubmissionIdAsync(int submissionId, CancellationToken ct = default);
    void Add(LabSubmissionFile file);
}
