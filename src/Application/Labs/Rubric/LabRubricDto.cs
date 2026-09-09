namespace EducationAssistant.Application.Labs.Rubric;

public sealed record RubricLabIdentityDto(
    int Number,
    string Title,
    string? Topic);

public sealed record RubricCriterionDto(
    string CriterionId,
    bool Enabled,
    string Component,            // code | report | both
    string Title,
    string Description,
    bool Required,
    string SeverityIfMissing,    // low | medium | high
    string EvidenceExpectation);

public sealed record RubricForbiddenPatternDto(
    string PatternId,
    string Component,            // code | report | both
    string Title,
    string Severity,             // low | medium | high
    string Description);

public sealed record LabRubricDto(
    RubricLabIdentityDto LabIdentity,
    IReadOnlyList<RubricCriterionDto> Criteria,
    IReadOnlyList<RubricForbiddenPatternDto> ForbiddenOrWrongPatterns,
    IReadOnlyList<string> TestingRequirements,
    IReadOnlyList<string> ReportRequirements,
    string? VariantRules,
    IReadOnlyList<string> CriticalFailConditions,
    string? TeacherGradingNote);
