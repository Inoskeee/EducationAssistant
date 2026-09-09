using System.Text.Json;

namespace EducationAssistant.Application.Labs.Rubric;

/// <summary>
/// Validates and normalizes a teacher-edited rubric DTO.
/// Trims strings, drops empty list entries, enforces field constraints,
/// and rejects banned score-style fields.
/// </summary>
public static class LabRubricNormalizer
{
    public const int MaxCriterionTitleChars = 200;
    public const int MaxCriterionDescriptionChars = 2_000;
    public const int MaxEvidenceExpectationChars = 1_000;
    public const int MaxPatternTitleChars = 200;
    public const int MaxPatternDescriptionChars = 2_000;
    public const int MaxRequirementChars = 1_000;
    public const int MaxVariantRulesChars = 4_000;
    public const int MaxTeacherGradingNoteChars = 2_000;

    /// <summary>
    /// Banned root- or child-field names. Project moved off score-based grading and AI must never see these.
    /// </summary>
    public static readonly IReadOnlySet<string> BannedFieldNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "score", "scores", "points", "weight", "percent", "max_points", "scoring_policy",
    };

    private static readonly IReadOnlySet<string> AllowedComponents =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "code", "report", "both" };

    private static readonly IReadOnlySet<string> AllowedSeverities =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "low", "medium", "high" };

    public sealed record NormalizationResult(
        bool IsValid,
        LabRubricDto? Rubric,
        IReadOnlyList<string> Errors,
        IReadOnlyList<string> Warnings);

    /// <summary>Validates and normalizes the DTO. Returns the canonical form on success.</summary>
    public static NormalizationResult Normalize(LabRubricDto input)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        // Identity
        var identity = new RubricLabIdentityDto(
            input.LabIdentity.Number,
            (input.LabIdentity.Title ?? string.Empty).Trim(),
            string.IsNullOrWhiteSpace(input.LabIdentity.Topic) ? null : input.LabIdentity.Topic!.Trim());

        // Criteria
        var seenCriterionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var criteria = new List<RubricCriterionDto>();
        for (var idx = 0; idx < input.Criteria.Count; idx++)
        {
            var c = input.Criteria[idx];
            var prefix = $"criteria[{idx}]";

            var id = (c.CriterionId ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(id)) errors.Add($"{prefix}.criterion_id_required");
            else if (BannedFieldNames.Contains(id)) errors.Add($"{prefix}.criterion_id_banned");
            else if (!seenCriterionIds.Add(id)) errors.Add($"{prefix}.criterion_id_duplicate:{id}");

            var component = (c.Component ?? string.Empty).Trim().ToLowerInvariant();
            if (!AllowedComponents.Contains(component)) errors.Add($"{prefix}.component_invalid");

            var title = (c.Title ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(title)) errors.Add($"{prefix}.title_required");
            else if (title.Length > MaxCriterionTitleChars) errors.Add($"{prefix}.title_too_long");

            var description = (c.Description ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(description)) errors.Add($"{prefix}.description_required");
            else if (description.Length > MaxCriterionDescriptionChars) errors.Add($"{prefix}.description_too_long");

            var severity = (c.SeverityIfMissing ?? string.Empty).Trim().ToLowerInvariant();
            if (!AllowedSeverities.Contains(severity)) errors.Add($"{prefix}.severity_if_missing_invalid");

            var evidence = (c.EvidenceExpectation ?? string.Empty).Trim();
            if (evidence.Length > MaxEvidenceExpectationChars) errors.Add($"{prefix}.evidence_expectation_too_long");

            criteria.Add(new RubricCriterionDto(
                id, c.Enabled, component, title, description, c.Required, severity, evidence));
        }

        if (criteria.Count == 0) warnings.Add("criteria_empty");
        if (criteria.Count > 0 && criteria.All(x => !x.Enabled)) warnings.Add("all_criteria_disabled");

        // Forbidden patterns
        var seenPatternIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var forbidden = new List<RubricForbiddenPatternDto>();
        for (var idx = 0; idx < input.ForbiddenOrWrongPatterns.Count; idx++)
        {
            var p = input.ForbiddenOrWrongPatterns[idx];
            var prefix = $"forbidden_or_wrong_patterns[{idx}]";

            var id = (p.PatternId ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(id)) errors.Add($"{prefix}.pattern_id_required");
            else if (BannedFieldNames.Contains(id)) errors.Add($"{prefix}.pattern_id_banned");
            else if (!seenPatternIds.Add(id)) errors.Add($"{prefix}.pattern_id_duplicate:{id}");

            var component = (p.Component ?? string.Empty).Trim().ToLowerInvariant();
            if (!AllowedComponents.Contains(component)) errors.Add($"{prefix}.component_invalid");

            var severity = (p.Severity ?? string.Empty).Trim().ToLowerInvariant();
            if (!AllowedSeverities.Contains(severity)) errors.Add($"{prefix}.severity_invalid");

            var title = (p.Title ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(title)) errors.Add($"{prefix}.title_required");
            else if (title.Length > MaxPatternTitleChars) errors.Add($"{prefix}.title_too_long");

            var description = (p.Description ?? string.Empty).Trim();
            if (description.Length > MaxPatternDescriptionChars) errors.Add($"{prefix}.description_too_long");

            forbidden.Add(new RubricForbiddenPatternDto(id, component, title, severity, description));
        }

        var testing = NormalizeStringList(input.TestingRequirements, "testing_requirements", errors);
        var reportReq = NormalizeStringList(input.ReportRequirements, "report_requirements", errors);
        var criticalFail = NormalizeStringList(input.CriticalFailConditions, "critical_fail_conditions", errors);

        var variant = string.IsNullOrWhiteSpace(input.VariantRules) ? null : input.VariantRules!.Trim();
        if (variant is { Length: > MaxVariantRulesChars }) errors.Add("variant_rules_too_long");

        var note = string.IsNullOrWhiteSpace(input.TeacherGradingNote) ? null : input.TeacherGradingNote!.Trim();
        if (note is { Length: > MaxTeacherGradingNoteChars }) errors.Add("teacher_grading_note_too_long");

        if (errors.Count > 0)
            return new NormalizationResult(false, null, errors, warnings);

        var normalized = new LabRubricDto(identity, criteria, forbidden, testing, reportReq, variant, criticalFail, note);
        return new NormalizationResult(true, normalized, errors, warnings);
    }

    /// <summary>Scans raw JSON for banned score-style fields anywhere in the document.</summary>
    public static IReadOnlyList<string> FindBannedFields(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var hits = new List<string>();
            Walk(doc.RootElement, string.Empty, hits);
            return hits;
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }

        static void Walk(JsonElement el, string path, List<string> hits)
        {
            switch (el.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var prop in el.EnumerateObject())
                    {
                        var childPath = string.IsNullOrEmpty(path) ? prop.Name : $"{path}.{prop.Name}";
                        if (BannedFieldNames.Contains(prop.Name)) hits.Add(childPath);
                        Walk(prop.Value, childPath, hits);
                    }
                    break;
                case JsonValueKind.Array:
                    var i = 0;
                    foreach (var item in el.EnumerateArray())
                    {
                        Walk(item, $"{path}[{i++}]", hits);
                    }
                    break;
            }
        }
    }

    private static IReadOnlyList<string> NormalizeStringList(IReadOnlyList<string> list, string field, List<string> errors)
    {
        var result = new List<string>();
        for (var idx = 0; idx < list.Count; idx++)
        {
            var s = (list[idx] ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(s)) continue; // drop empty silently
            if (s.Length > MaxRequirementChars)
            {
                errors.Add($"{field}[{idx}].too_long");
                continue;
            }
            result.Add(s);
        }
        return result;
    }
}
