namespace EducationAssistant.Domain.Labs;

public sealed class LaboratoryWorkEvaluationProfile
{
    private LaboratoryWorkEvaluationProfile() { }

    public int Id { get; private set; }
    public int LaboratoryWorkId { get; private set; }
    public string? TeacherPrompt { get; private set; }
    public string? CompiledRubricJson { get; private set; }
    public int RubricVersion { get; private set; }
    public string SourceFingerprint { get; private set; } = string.Empty;
    public DateTimeOffset? CompiledAtUtc { get; private set; }
    public RubricCompileStatus CompileStatus { get; private set; }
    public string? CompileError { get; private set; }

    // task18: editable rubric metadata
    public bool IsRubricManuallyEdited { get; private set; }
    public DateTimeOffset? RubricUpdatedAtUtc { get; private set; }
    public int? RubricUpdatedByUserId { get; private set; }
    public string? RubricContentHash { get; private set; }

    public LaboratoryWork LaboratoryWork { get; private set; } = null!;

    public static LaboratoryWorkEvaluationProfile Create(int labId, string? teacherPrompt, string fingerprint) =>
        new()
        {
            LaboratoryWorkId = labId,
            TeacherPrompt = teacherPrompt,
            SourceFingerprint = fingerprint,
            CompileStatus = RubricCompileStatus.Pending,
            RubricVersion = 0,
        };

    /// <summary>Updates prompt/fingerprint; marks pending only when fingerprint actually changed.</summary>
    public bool UpdateAndCheckChanged(string? teacherPrompt, string newFingerprint)
    {
        TeacherPrompt = teacherPrompt;
        if (SourceFingerprint == newFingerprint)
            return false;

        SourceFingerprint = newFingerprint;
        CompileStatus = RubricCompileStatus.Pending;
        CompiledRubricJson = null;
        CompileError = null;
        return true;
    }

    public void MarkReady(string rubricJson, string rubricContentHash)
    {
        CompiledRubricJson = rubricJson;
        CompileStatus = RubricCompileStatus.Ready;
        CompiledAtUtc = DateTimeOffset.UtcNow;
        RubricVersion++;
        CompileError = null;
        RubricContentHash = rubricContentHash;
        IsRubricManuallyEdited = false;
        RubricUpdatedAtUtc = null;
        RubricUpdatedByUserId = null;
    }

    public void MarkFailed(string error)
    {
        CompileStatus = RubricCompileStatus.Failed;
        CompileError = error;
    }

    /// <summary>
    /// Manual save from the teacher rubric editor. Persists canonical JSON, bumps version,
    /// updates content hash to invalidate analysis cache, and stamps the editor.
    /// </summary>
    public void UpdateRubricManually(string rubricJson, int updatedByUserId, string rubricContentHash)
    {
        CompiledRubricJson = rubricJson;
        CompileStatus = RubricCompileStatus.Ready;
        CompileError = null;
        RubricVersion++;
        IsRubricManuallyEdited = true;
        RubricUpdatedAtUtc = DateTimeOffset.UtcNow;
        RubricUpdatedByUserId = updatedByUserId;
        RubricContentHash = rubricContentHash;
        if (CompiledAtUtc is null) CompiledAtUtc = RubricUpdatedAtUtc;
    }
}
