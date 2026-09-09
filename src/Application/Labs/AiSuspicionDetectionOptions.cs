namespace EducationAssistant.Application.Labs;

public sealed class AiSuspicionDetectionOptions
{
    public const string SectionName = "AiSuspicionDetection";

    public bool Enabled { get; init; } = true;
    public double ConfidenceThreshold { get; init; } = 0.65;
    public int MaxFragmentsPerSubmission { get; init; } = 20;

    /// <summary>
    /// Controls the aggressiveness of suspicious-fragment detection prompts.
    /// conservative — higher confidence threshold emphasis (fewer false positives);
    /// balanced     — default multi-signal algorithm;
    /// aggressive   — lower effective threshold, report more candidates.
    /// </summary>
    public string TeacherHintsMode { get; init; } = "balanced"; // conservative | balanced | aggressive
}
