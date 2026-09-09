namespace EducationAssistant.Application.Labs;

public interface ILabAnalysisProcessor
{
    Task ProcessAsync(int submissionId, CancellationToken ct = default);
}
