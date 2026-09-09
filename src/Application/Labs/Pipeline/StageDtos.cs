using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Labs.Pipeline;

// ── Lab identity / runtime context shared by every agent ──────────────────────
public sealed record LabRuntimeContext(
    int LabNumber,
    string LabTitle,
    LabComponentType Component,
    string? CompiledRubricJson,
    string? TeacherPrompt,
    string? DescriptionFallback);

// ── Review agent (code or report) ─────────────────────────────────────────────
public sealed record ReviewAgentInput(
    LabRuntimeContext Context,
    Artifact Artifact);

public sealed record EvidenceDto(
    string? File,
    string? Function,
    int? LineStart,
    int? LineEnd,
    string? Section,
    int? Page,
    string? Quote);

public sealed record IssueDto(
    string? IssueId,
    string Domain,            // code | report | testing
    string Severity,          // low | medium | high
    string Category,
    string TopicKey,
    string Title,
    string Explanation,
    IReadOnlyList<EvidenceDto> Evidence,
    string? Recommendation);

public sealed record CriterionResultDto(
    string CriterionId,
    string Title,
    string Component,         // code | report | both
    string Status,            // met | partial | missing | not_applicable | unknown
    bool? Required,
    IReadOnlyList<EvidenceDto> Evidence,
    IReadOnlyList<string> IssueIds,
    string? Notes);

public sealed record ReviewAgentOutput(
    IReadOnlyList<CriterionResultDto> CriterionResults,
    IReadOnlyList<IssueDto> Issues,
    object? CodeObservations,         // raw JSON node, opaque to aggregator
    object? ReportObservations,
    object? TestingObservations,
    object? TeacherSummary);

// ── Suspicion agent ───────────────────────────────────────────────────────────
public sealed record SuspicionAgentInput(
    LabRuntimeContext Context,
    Artifact Artifact,
    string TeacherHintsMode);

public sealed record SuspicionFragmentDto(
    string Type,                           // code | report
    string Category,
    string ConfidenceLevel,                // low | medium | high
    IReadOnlyList<string> Signals,
    string Reason,
    string Excerpt,
    string? File,
    string? Function,
    int? LineStart,
    int? LineEnd,
    string? Section,
    int? Page,
    IReadOnlyList<string> TeacherQuestions);

public sealed record SuspicionAgentOutput(
    IReadOnlyList<SuspicionFragmentDto> Fragments);

// ── Recommendation agent ──────────────────────────────────────────────────────
public sealed record CompactReviewIssueFact(
    string IssueId,
    string Domain,
    string Severity,
    string Category,
    string TopicKey,
    string Title,
    string EvidenceSummary);

public sealed record CompactReviewCriterionFact(
    string CriterionId,
    string Title,
    string Component,
    string Status);

public sealed record StudentRecommendationInput(
    LabRuntimeContext Context,
    LabComponentType Component,
    IReadOnlyList<CompactReviewIssueFact> Issues,
    IReadOnlyList<CompactReviewCriterionFact> Criteria,
    string? StudentSummaryHint);

public sealed record PriorityActionLink(string Type, string Ref);

public sealed record PriorityActionDto(
    string ActionId,
    string Title,
    string WhyItMatters,
    IReadOnlyList<string> HowToFix,
    string Effort,                       // S | M | L
    string ExpectedResult,
    IReadOnlyList<PriorityActionLink> Links);

public sealed record FeedbackRecommendationDto(
    string RecId,
    string Title,
    string WhatToChange,
    string Priority,                     // low | medium | high
    string? File,
    string? Function,
    int? Line,
    string? Section,
    int? Page,
    string? ExampleBefore,
    string? ExampleAfter,
    string? ExampleGood,
    IReadOnlyList<string> Steps);

public sealed record StudentFeedbackBlockDto(
    string Summary,
    IReadOnlyList<FeedbackRecommendationDto> Recommendations);

public sealed record StudentRecommendationOutput(
    string OverallSummary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<PriorityActionDto> PriorityActions,
    StudentFeedbackBlockDto? CodeFeedback,
    StudentFeedbackBlockDto? ReportFeedback);

// ── Agent abstractions ────────────────────────────────────────────────────────
public interface ICodeReviewAgent
{
    string PromptVersion { get; }
    string Model { get; }
    Task<ReviewAgentOutput> ReviewAsync(ReviewAgentInput input, CancellationToken ct);
}

public interface IReportReviewAgent
{
    string PromptVersion { get; }
    string Model { get; }
    Task<ReviewAgentOutput> ReviewAsync(ReviewAgentInput input, CancellationToken ct);
}

public interface ISuspicionAgent
{
    string PromptVersion { get; }
    string Model { get; }
    Task<SuspicionAgentOutput> DetectAsync(SuspicionAgentInput input, CancellationToken ct);
}

public interface IStudentRecommendationAgent
{
    string PromptVersion { get; }
    string Model { get; }
    Task<StudentRecommendationOutput> WriteAsync(StudentRecommendationInput input, CancellationToken ct);
}
