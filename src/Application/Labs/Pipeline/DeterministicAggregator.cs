using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Labs.Pipeline;

public sealed record AggregatedReview(
    IReadOnlyList<CriterionResultDto> Criteria,
    IReadOnlyList<IssueDto> Issues,
    object? CodeObservations,
    object? ReportObservations,
    object? TestingObservations,
    object? TeacherSummary,
    LabReviewDerivedMetrics Metrics,
    IReadOnlyList<CompactReviewIssueFact> CompactIssues,
    IReadOnlyList<CompactReviewCriterionFact> CompactCriteria);

public static class DeterministicAggregator
{
    public static AggregatedReview Aggregate(
        ReviewAgentOutput? codeReview,
        ReviewAgentOutput? reportReview,
        LabAnalysisPipelineOptions options)
    {
        var rawIssues = new List<IssueDto>();
        if (codeReview is not null) rawIssues.AddRange(NormalizeIssues(codeReview.Issues, defaultDomain: "code"));
        if (reportReview is not null) rawIssues.AddRange(NormalizeIssues(reportReview.Issues, defaultDomain: "report"));

        var deduped = DedupeIssues(rawIssues);
        var withIds = AssignStableIssueIds(deduped);
        var sortedIssues = SortIssues(withIds);

        var rawCriteria = new List<CriterionResultDto>();
        if (codeReview is not null) rawCriteria.AddRange(codeReview.CriterionResults);
        if (reportReview is not null) rawCriteria.AddRange(reportReview.CriterionResults);
        var sortedCriteria = MergeAndSortCriteria(rawCriteria);

        var metrics = ComputeMetrics(sortedIssues, sortedCriteria);

        var compactIssues = sortedIssues
            .Take(options.MaxIssuesForRecommendations)
            .Select(i => new CompactReviewIssueFact(
                i.IssueId ?? string.Empty,
                i.Domain,
                i.Severity,
                i.Category,
                i.TopicKey,
                i.Title,
                BuildEvidenceSummary(i.Evidence, options.MaxEvidenceQuoteChars)))
            .ToList();

        var compactCriteria = sortedCriteria
            .Select(c => new CompactReviewCriterionFact(c.CriterionId, c.Title, c.Component, c.Status))
            .ToList();

        return new AggregatedReview(
            sortedCriteria, sortedIssues,
            codeReview?.CodeObservations,
            reportReview?.ReportObservations ?? codeReview?.ReportObservations,
            FirstNonNull(codeReview?.TestingObservations, reportReview?.TestingObservations),
            FirstNonNull(codeReview?.TeacherSummary, reportReview?.TeacherSummary),
            metrics,
            compactIssues,
            compactCriteria);
    }

    // ── Issue normalization ───────────────────────────────────────────────────
    private static IEnumerable<IssueDto> NormalizeIssues(IEnumerable<IssueDto> issues, string defaultDomain)
    {
        foreach (var raw in issues)
        {
            yield return raw with
            {
                Domain = NormalizeDomain(raw.Domain, defaultDomain),
                Severity = NormalizeSeverity(raw.Severity),
                Category = string.IsNullOrWhiteSpace(raw.Category) ? "other" : raw.Category.Trim().ToLowerInvariant(),
                TopicKey = string.IsNullOrWhiteSpace(raw.TopicKey) ? "general" : raw.TopicKey.Trim().ToLowerInvariant(),
                Title = (raw.Title ?? string.Empty).Trim(),
                Explanation = (raw.Explanation ?? string.Empty).Trim(),
                Recommendation = string.IsNullOrWhiteSpace(raw.Recommendation) ? null : raw.Recommendation!.Trim(),
                Evidence = raw.Evidence ?? Array.Empty<EvidenceDto>(),
            };
        }
    }

    private static string NormalizeDomain(string domain, string defaultDomain)
    {
        var normalized = (domain ?? string.Empty).Trim().ToLowerInvariant();
        return normalized switch
        {
            "code" or "report" or "testing" => normalized,
            _ => defaultDomain,
        };
    }

    private static string NormalizeSeverity(string severity)
        => (severity ?? "low").Trim().ToLowerInvariant() switch
        {
            "high" or "critical" => "high",
            "medium" or "warning" => "medium",
            _ => "low",
        };

    // ── Issue de-duplication ──────────────────────────────────────────────────
    private static List<IssueDto> DedupeIssues(IEnumerable<IssueDto> issues)
    {
        // Two issues are the same if domain+category+topic+normalized-title collide on the same primary location.
        var seen = new Dictionary<string, IssueDto>(StringComparer.Ordinal);
        foreach (var issue in issues)
        {
            var key = BuildIssueDedupeKey(issue);
            if (seen.TryGetValue(key, out var existing))
            {
                // Keep the higher-severity copy as primary; merge evidence from the other.
                seen[key] = SeverityRank(issue.Severity) > SeverityRank(existing.Severity)
                    ? MergeIssues(issue, existing)
                    : MergeIssues(existing, issue);
                continue;
            }
            seen[key] = issue;
        }
        return seen.Values.ToList();
    }

    private static string BuildIssueDedupeKey(IssueDto issue)
    {
        var first = issue.Evidence?.FirstOrDefault();
        var file = first?.File ?? string.Empty;
        var func = first?.Function ?? string.Empty;
        var line = first?.LineStart?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        var title = NormalizeForKey(issue.Title);
        return string.Join('|', issue.Domain, issue.Category, issue.TopicKey, file, func, line, title);
    }

    private static IssueDto MergeIssues(IssueDto primary, IssueDto secondary)
    {
        var mergedEvidence = (primary.Evidence ?? Array.Empty<EvidenceDto>())
            .Concat(secondary.Evidence ?? Array.Empty<EvidenceDto>())
            .Where(e => e is not null)
            .DistinctBy(e => string.Join('|', e.File ?? string.Empty, e.Function ?? string.Empty,
                e.LineStart?.ToString() ?? string.Empty, e.Section ?? string.Empty, e.Quote ?? string.Empty))
            .ToList();
        return primary with { Evidence = mergedEvidence };
    }

    // ── Stable issue IDs ──────────────────────────────────────────────────────
    private static List<IssueDto> AssignStableIssueIds(IEnumerable<IssueDto> issues)
    {
        var counter = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new List<IssueDto>();
        foreach (var issue in issues
            .OrderBy(i => i.Domain, StringComparer.Ordinal)
            .ThenBy(i => i.Category, StringComparer.Ordinal)
            .ThenBy(i => i.TopicKey, StringComparer.Ordinal)
            .ThenBy(BuildIssueDedupeKey, StringComparer.Ordinal))
        {
            var prefix = (issue.Domain.ToUpperInvariant());
            var keyBase = $"{prefix}-{Sanitize(issue.Category)}-{Sanitize(issue.TopicKey)}";
            if (!counter.TryGetValue(keyBase, out var n)) n = 0;
            counter[keyBase] = ++n;
            result.Add(issue with { IssueId = $"{keyBase}-{n}" });
        }
        return result;
    }

    private static string Sanitize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            else if (c == '_' || c == '-') sb.Append(c);
        }
        return sb.Length == 0 ? "x" : sb.ToString();
    }

    // ── Sorting ───────────────────────────────────────────────────────────────
    private static List<IssueDto> SortIssues(IEnumerable<IssueDto> issues)
        => issues
            .OrderByDescending(i => SeverityRank(i.Severity))
            .ThenBy(i => i.Domain, StringComparer.Ordinal)
            .ThenBy(i => i.Category, StringComparer.Ordinal)
            .ThenBy(i => i.IssueId, StringComparer.Ordinal)
            .ToList();

    private static int SeverityRank(string s) => s switch
    {
        "high" => 3,
        "medium" => 2,
        "low" => 1,
        _ => 0,
    };

    private static List<CriterionResultDto> MergeAndSortCriteria(IEnumerable<CriterionResultDto> criteria)
    {
        // Same criterion_id from both code and report reviewer can show up with different status.
        // Keep the worse status (priority: missing > partial > unknown > met > not_applicable).
        var byId = new Dictionary<string, CriterionResultDto>(StringComparer.Ordinal);
        foreach (var c in criteria)
        {
            if (string.IsNullOrEmpty(c.CriterionId)) continue;
            if (byId.TryGetValue(c.CriterionId, out var existing))
            {
                byId[c.CriterionId] = StatusRank(c.Status) > StatusRank(existing.Status) ? c : existing;
            }
            else
            {
                byId[c.CriterionId] = c;
            }
        }
        return byId.Values
            .OrderBy(c => c.CriterionId, StringComparer.Ordinal)
            .ToList();
    }

    private static int StatusRank(string s) => s switch
    {
        "missing" => 5,
        "partial" => 4,
        "unknown" => 3,
        "met" => 2,
        "not_applicable" => 1,
        _ => 0,
    };

    // ── Derived metrics ───────────────────────────────────────────────────────
    public static LabReviewDerivedMetrics ComputeMetrics(
        IReadOnlyList<IssueDto> issues, IReadOnlyList<CriterionResultDto> criteria)
    {
        int high = 0, medium = 0, low = 0;
        foreach (var i in issues)
        {
            switch (i.Severity)
            {
                case "high": high++; break;
                case "medium": medium++; break;
                case "low": low++; break;
            }
        }

        int met = 0, partial = 0, missing = 0, unknown = 0;
        bool hasMissingRequired = false;
        foreach (var c in criteria)
        {
            switch (c.Status)
            {
                case "met": met++; break;
                case "partial": partial++; break;
                case "missing":
                    missing++;
                    if (c.Required == true) hasMissingRequired = true;
                    break;
                case "not_applicable": break;
                default: unknown++; break;
            }
        }

        var status = ComputeReviewStatus(high, medium, low, missing, partial, hasMissingRequired);

        // RecommendationsTotal is unknown at this stage — it's filled later by the orchestrator
        // after StudentRecommendationAgent runs, then re-derived.
        return new LabReviewDerivedMetrics(
            high + medium + low, high, medium, low,
            RecommendationsTotal: 0,
            met, partial, missing, unknown,
            status);
    }

    public static string ComputeReviewStatus(
        int high, int medium, int low, int missing, int partial, bool hasMissingRequired)
    {
        if (high > 0 || hasMissingRequired) return "critical";
        if (medium > 0 || missing > 0 || partial > 0) return "needs_attention";
        if (low > 0) return "has_remarks";
        return "ok";
    }

    private static string BuildEvidenceSummary(IReadOnlyList<EvidenceDto>? evidence, int maxQuoteChars)
    {
        if (evidence is null || evidence.Count == 0) return string.Empty;
        var first = evidence[0];
        var loc = new StringBuilder();
        if (!string.IsNullOrEmpty(first.File)) loc.Append(first.File);
        if (!string.IsNullOrEmpty(first.Function)) loc.Append(' ').Append(first.Function).Append("()");
        if (first.LineStart.HasValue) loc.Append(' ').Append('L').Append(first.LineStart.Value);
        if (!string.IsNullOrEmpty(first.Section)) loc.Append(' ').Append(first.Section);
        if (!string.IsNullOrEmpty(first.Quote))
        {
            var q = first.Quote!;
            if (q.Length > maxQuoteChars) q = q[..maxQuoteChars] + "…";
            loc.Append(": ").Append(q);
        }
        return loc.ToString().Trim();
    }

    private static T? FirstNonNull<T>(T? a, T? b) where T : class => a ?? b;

    private static string NormalizeForKey(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            else if (c == ' ') sb.Append('-');
        }
        return sb.Length > 64 ? sb.ToString(0, 64) : sb.ToString();
    }
}
