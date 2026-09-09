namespace EducationAssistant.Application.Abstractions;

public interface ILabRubricCompiler
{
    Task CompileAsync(int labId, CancellationToken ct = default);
}
