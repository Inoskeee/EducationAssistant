namespace EducationAssistant.Application.Abstractions;

public interface ILabAnalysisJobScheduler
{
    void Enqueue(int submissionId);
}
