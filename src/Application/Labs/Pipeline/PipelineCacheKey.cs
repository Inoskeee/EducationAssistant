using System.Text;

namespace EducationAssistant.Application.Labs.Pipeline;

public static class PipelineCacheKey
{
    public static string ForFinal(
        int labId,
        string component,
        string artifactHash,
        string rubricFingerprint,
        string teacherPromptHash,
        string promptVersion,
        string model,
        string profile)
    {
        var raw = string.Join('|',
            "final",
            labId.ToString(),
            component,
            artifactHash,
            rubricFingerprint,
            teacherPromptHash,
            promptVersion,
            model,
            profile);
        return ArtifactPreprocessor.ComputeSha256Hex(raw);
    }

    public static string ForStage(
        string stageName,
        int labId,
        string component,
        string artifactHash,
        string inputHash,
        string promptVersion,
        string model,
        string profile)
    {
        var raw = string.Join('|',
            "stage",
            stageName,
            labId.ToString(),
            component,
            artifactHash,
            inputHash,
            promptVersion,
            model,
            profile);
        return ArtifactPreprocessor.ComputeSha256Hex(raw);
    }

    public static string HashStringNullable(string? s)
        => string.IsNullOrEmpty(s) ? "0" : ArtifactPreprocessor.ComputeSha256Hex(s);

}
