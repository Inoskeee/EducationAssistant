namespace EducationAssistant.Application.Abstractions;

public interface ILabRubricJobScheduler
{
    void Enqueue(int labId);
}
