namespace EducationAssistant.Domain.Labs;

public sealed class LabSubmissionSuspiciousFragment
{
    private LabSubmissionSuspiciousFragment() { }

    public int Id { get; private set; }
    public int LabSubmissionId { get; private set; }
    public string FragmentType { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string ConfidenceLevel { get; private set; } = "low"; // low | medium | high — UI source of truth
    public decimal Confidence { get; private set; }              // backend-derived numeric, used for sorting only
    public string? SignalsJson { get; private set; }             // JSON-serialized array of signal names
    public string Reason { get; private set; } = string.Empty;
    public string Excerpt { get; private set; } = string.Empty;
    public string? FilePath { get; private set; }
    public string? FunctionName { get; private set; }
    public int? LineStart { get; private set; }
    public int? LineEnd { get; private set; }
    public string? Section { get; private set; }
    public int? Page { get; private set; }
    public string? TeacherQuestionsJson { get; private set; }
    public string? DetectorModel { get; private set; }
    public string? DetectorSchemaVersion { get; private set; }
    public DateTimeOffset DetectedAtUtc { get; private set; }

    public LabSubmission? Submission { get; private set; }

    public static LabSubmissionSuspiciousFragment Create(
        int labSubmissionId,
        string fragmentType,
        string category,
        string confidenceLevel,
        decimal confidence,
        string? signalsJson,
        string reason,
        string excerpt,
        string? filePath,
        string? functionName,
        int? lineStart,
        int? lineEnd,
        string? section,
        int? page,
        string? teacherQuestionsJson,
        string? detectorModel,
        string? detectorSchemaVersion)
    {
        return new LabSubmissionSuspiciousFragment
        {
            LabSubmissionId = labSubmissionId,
            FragmentType = fragmentType,
            Category = category,
            ConfidenceLevel = string.IsNullOrEmpty(confidenceLevel) ? "low" : confidenceLevel,
            Confidence = confidence,
            SignalsJson = signalsJson,
            Reason = reason,
            Excerpt = excerpt,
            FilePath = filePath,
            FunctionName = functionName,
            LineStart = lineStart,
            LineEnd = lineEnd,
            Section = section,
            Page = page,
            TeacherQuestionsJson = teacherQuestionsJson,
            DetectorModel = detectorModel,
            DetectorSchemaVersion = detectorSchemaVersion,
            DetectedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
