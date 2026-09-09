namespace EducationAssistant.Domain.Labs;

public sealed class LabAnalysisStageCache
{
    private LabAnalysisStageCache() { }

    public int Id { get; private set; }
    public string CacheKey { get; private set; } = string.Empty;
    public string StageName { get; private set; } = string.Empty;
    public int LabId { get; private set; }
    public string? Component { get; private set; }
    public string ArtifactHash { get; private set; } = string.Empty;
    public string PromptVersion { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string InputHash { get; private set; } = string.Empty;
    public string ResultJson { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static LabAnalysisStageCache Create(
        string cacheKey,
        string stageName,
        int labId,
        string? component,
        string artifactHash,
        string promptVersion,
        string model,
        string inputHash,
        string resultJson)
    {
        return new LabAnalysisStageCache
        {
            CacheKey = cacheKey,
            StageName = stageName,
            LabId = labId,
            Component = component,
            ArtifactHash = artifactHash,
            PromptVersion = promptVersion,
            Model = model,
            InputHash = inputHash,
            ResultJson = resultJson,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
