namespace EducationAssistant.Application.Labs.Pipeline;

public sealed class LabAnalysisStageFailedException : Exception
{
    public string StageName { get; }

    public LabAnalysisStageFailedException(string stageName, string message, Exception? inner = null)
        : base(message, inner)
    {
        StageName = stageName;
    }
}
