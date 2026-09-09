using System.Text.Json;
using EducationAssistant.Domain.Labs;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Analytics;

public static class TopicWeaknessCalculator
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    public static string PrettifyTopicKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return key;
        return string.Join(' ', key.Split('_', '-')
            .Select(w => w.Length > 0 ? char.ToUpperInvariant(w[0]) + w[1..] : w));
    }

    // ── Raw parsing ───────────────────────────────────────────────────────────

    /// <summary>
    /// Parses issue_items from a single ResultJson.
    /// Returns per-topic (high, medium, low) issue counts.
    /// Severity falls back to "low" when the field is absent.
    /// Topic key falls back to "category" when "topic_key" is missing.
    /// Source priority: review.issue_items (v3.0) → analytics.issue_items (v1) → student_view.analytics.issue_items (legacy).
    /// </summary>
    public static IReadOnlyList<(string TopicKey, int High, int Medium, int Low)> ParseTopicIssues(
        string resultJson, int submissionId, ILogger logger)
    {
        try
        {
            var json = AnalyticsHelper.StripMarkdownFences(resultJson);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            JsonElement issues = default;
            var hasIssues = false;

            if (root.TryGetProperty("review", out var review)
                && review.TryGetProperty("issue_items", out var reviewIssues)
                && reviewIssues.ValueKind == JsonValueKind.Array)
            {
                issues = reviewIssues;
                hasIssues = true;
            }
            else if (root.TryGetProperty("analytics", out var analytics)
                     && analytics.TryGetProperty("issue_items", out var v1Issues)
                     && v1Issues.ValueKind == JsonValueKind.Array)
            {
                issues = v1Issues;
                hasIssues = true;
            }
            else if (root.TryGetProperty("student_view", out var sv)
                     && sv.TryGetProperty("analytics", out var svA)
                     && svA.TryGetProperty("issue_items", out var svIssues)
                     && svIssues.ValueKind == JsonValueKind.Array)
            {
                issues = svIssues;
                hasIssues = true;
            }

            if (!hasIssues) return Array.Empty<(string, int, int, int)>();

            var byTopic = new Dictionary<string, (int h, int m, int l)>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in issues.EnumerateArray())
            {
                try
                {
                    string? topicKey = null;
                    if (item.TryGetProperty("topic_key", out var tk))
                        topicKey = tk.GetString();

                    if (string.IsNullOrWhiteSpace(topicKey))
                    {
                        topicKey = item.TryGetProperty("category", out var c)
                            ? c.GetString() ?? "other"
                            : "other";
                    }

                    var severity = item.TryGetProperty("severity", out var s)
                        ? s.GetString()?.ToLowerInvariant()
                        : null;

                    var cur = byTopic.GetValueOrDefault(topicKey!);
                    byTopic[topicKey!] = severity switch
                    {
                        "high" => (cur.h + 1, cur.m, cur.l),
                        "medium" => (cur.h, cur.m + 1, cur.l),
                        _ => (cur.h, cur.m, cur.l + 1) // "low" or absent → low
                    };
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to parse issue item in submission {Id}", submissionId);
                }
            }

            return byTopic.Select(kvp => (kvp.Key, kvp.Value.h, kvp.Value.m, kvp.Value.l)).ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to parse topic data for submission {Id}", submissionId);
            return Array.Empty<(string, int, int, int)>();
        }
    }

    // ── Student analytics ─────────────────────────────────────────────────────

    /// <summary>
    /// Computes top-5 weak topics for a student from their best submissions (ordered by lab number).
    /// Only topics in <paramref name="allowedTopics"/> are included.
    /// If allowedTopics is empty, all observed topics are eligible (no restriction).
    /// </summary>
    public static IReadOnlyList<TopicWeaknessDto> CalculateWeakTopics(
        IReadOnlyList<LabSubmission> bestByLab,
        IReadOnlySet<string> allowedTopics,
        TopicWeaknessWeightsOptions weights,
        ILogger logger)
    {
        if (bestByLab.Count == 0) return Array.Empty<TopicWeaknessDto>();

        var acc = BuildStudentAggregates(bestByLab, logger);
        if (acc.Count == 0) return Array.Empty<TopicWeaknessDto>();

        var eligible = FilterToAllowed(acc.Keys, allowedTopics).ToList();
        if (eligible.Count == 0) return Array.Empty<TopicWeaknessDto>();

        // "Recent" = the single most-recently completed lab (highest lab number)
        var recentLabNums = bestByLab
            .Where(s => s.LaboratoryWork != null)
            .Select(s => s.LaboratoryWork!.Number)
            .OrderByDescending(n => n)
            .Take(1)
            .ToHashSet();

        var maxSeverity = Math.Max(1, eligible.Max(k => acc[k].SeverityScore));
        var maxRecurrence = Math.Max(1, eligible.Max(k => acc[k].Recurrence));

        return eligible
            .Select(topicKey =>
            {
                var a = acc[topicKey];
                var normSeverity = (double)a.SeverityScore / maxSeverity;
                var normRecurrence = (double)a.Recurrence / maxRecurrence;

                var recentHits = a.LabNumbers.Count(ln => recentLabNums.Contains(ln));
                var normTrend = recentLabNums.Count > 0 ? (double)recentHits / recentLabNums.Count : 0.0;

                var weaknessScore = weights.Severity * normSeverity
                    + weights.Recurrence * normRecurrence
                    + weights.RecentTrend * normTrend;

                var affectedLabNums = a.LabNumbers.OrderBy(n => n).ToList();
                var trendLabel = recentHits > 0
                    ? (a.Recurrence > 1 ? "persistent" : "new")
                    : "improving";

                return new TopicWeaknessDto(
                    topicKey,
                    PrettifyTopicKey(topicKey),
                    Math.Round(weaknessScore, 3),
                    a.TotalHigh, a.TotalMedium, a.TotalLow,
                    a.Recurrence,
                    affectedLabNums,
                    trendLabel,
                    BuildStudentExplainability(a, affectedLabNums, trendLabel));
            })
            .OrderByDescending(d => d.WeaknessScore)
            .Take(5)
            .ToList();
    }

    public static IReadOnlyList<TopicRecommendationDto> BuildRecommendations(
        IReadOnlyList<TopicWeaknessDto> weakTopics,
        int maxCount = 3)
        => weakTopics
            .Take(maxCount)
            .Select(t => new TopicRecommendationDto(
                t.TopicKey,
                t.TopicLabel,
                BuildActions(t),
                BuildSuccessCriteria(t)))
            .ToList();

    // ── Group analytics ───────────────────────────────────────────────────────

    /// <summary>
    /// Computes top-5 systemically weak topics for a teacher group.
    /// </summary>
    public static IReadOnlyList<GroupTopicWeaknessDto> CalculateGroupWeakTopics(
        IReadOnlyList<LabSubmission> bestByStudentAndLab,
        int totalActiveStudents,
        IReadOnlySet<string> allowedTopics,
        TopicWeaknessWeightsOptions weights,
        ILogger logger)
    {
        if (bestByStudentAndLab.Count == 0 || totalActiveStudents == 0)
            return Array.Empty<GroupTopicWeaknessDto>();

        // Parse once per submission (paired with the submission object to avoid Id collision)
        var parsed = bestByStudentAndLab
            .Select(s => (
                Submission: s,
                Topics: s.Result?.ResultJson is { Length: > 0 } json
                    ? ParseTopicIssues(json, s.Id, logger)
                    : Array.Empty<(string, int, int, int)>()))
            .ToList();

        // By student: ordered list of (labNumber, parsedTopics)
        var byStudent = parsed
            .GroupBy(x => x.Submission.StudentUserId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(x => x.Submission.LaboratoryWork?.Number ?? 0)
                       .Select(x => (LabNum: x.Submission.LaboratoryWork?.Number ?? 0, x.Topics))
                       .ToList());

        var allTopicKeys = parsed
            .SelectMany(x => x.Topics.Select(t => t.TopicKey))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var eligible = FilterToAllowed(allTopicKeys, allowedTopics).ToList();
        if (eligible.Count == 0) return Array.Empty<GroupTopicWeaknessDto>();

        var results = eligible
            .Select(topicKey => ComputeGroupTopicMetrics(topicKey, byStudent, totalActiveStudents))
            .Where(r => r.AffectedStudents.Count > 0)
            .ToList();

        if (results.Count == 0) return Array.Empty<GroupTopicWeaknessDto>();

        var maxAvgSeverity = Math.Max(1.0, results.Max(r => r.AvgSeverity));

        return results
            .Select(r =>
            {
                var normSeverity = r.AvgSeverity / maxAvgSeverity;
                var impactScore = weights.GroupShareAffected * r.Share
                    + weights.GroupAverageSeverity * normSeverity
                    + weights.GroupTrendContribution * r.TrendContrib;

                var trendLabel = r.TrendContrib > 0.6 ? "persistent"
                    : r.TrendContrib > 0 ? "partial"
                    : "improving";

                return new GroupTopicWeaknessDto(
                    r.TopicKey,
                    PrettifyTopicKey(r.TopicKey),
                    Math.Round(impactScore, 3),
                    Math.Round(r.Share, 2),
                    Math.Round(r.AvgSeverity, 1),
                    trendLabel,
                    r.AffectedStudents,
                    BuildGroupExplainability(r.Share, r.AffectedStudents.Count, totalActiveStudents, trendLabel));
            })
            .OrderByDescending(d => d.GroupImpactScore)
            .Take(5)
            .ToList();
    }

    public static IReadOnlyList<ReteachRecommendationDto> BuildReteachRecommendations(
        IReadOnlyList<GroupTopicWeaknessDto> groupWeakTopics,
        int maxCount = 5)
        => groupWeakTopics
            .Take(maxCount)
            .Select(t =>
            {
                var priority = t.ShareOfStudentsAffected >= 0.5 && t.AverageSeverityScore >= 4 ? "high"
                    : t.ShareOfStudentsAffected >= 0.3 || t.AverageSeverityScore >= 2 ? "medium"
                    : "low";

                var trendText = t.TrendLabel switch
                {
                    "persistent" => "сохраняется в последних работах большинства студентов",
                    "partial" => "частично сохраняется",
                    _ => "улучшается"
                };

                var why = $"{Math.Round(t.ShareOfStudentsAffected * 100)}% группы " +
                    $"({t.AffectedStudentIds.Count} чел.) имеют ошибки по теме «{t.TopicLabel}». " +
                    $"Средняя тяжесть: {t.AverageSeverityScore:F1}. Динамика: {trendText}.";

                return new ReteachRecommendationDto(
                    t.TopicKey,
                    t.TopicLabel,
                    priority,
                    why,
                    t.AffectedStudentIds);
            })
            .ToList();

    // ── Private helpers ───────────────────────────────────────────────────────

    private sealed class TopicAcc
    {
        public int TotalHigh { get; set; }
        public int TotalMedium { get; set; }
        public int TotalLow { get; set; }
        public List<int> LabNumbers { get; } = new();
        public int SeverityScore => 3 * TotalHigh + 2 * TotalMedium + TotalLow;
        public int Recurrence => LabNumbers.Count;
    }

    private static Dictionary<string, TopicAcc> BuildStudentAggregates(
        IReadOnlyList<LabSubmission> bestByLab, ILogger logger)
    {
        var acc = new Dictionary<string, TopicAcc>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in bestByLab)
        {
            if (s.Result?.ResultJson is not { Length: > 0 } rawJson || s.LaboratoryWork is null)
                continue;

            var labNum = s.LaboratoryWork.Number;
            var seenInThisLab = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (topicKey, high, medium, low) in ParseTopicIssues(rawJson, s.Id, logger))
            {
                if (!acc.TryGetValue(topicKey, out var entry))
                {
                    entry = new TopicAcc();
                    acc[topicKey] = entry;
                }
                entry.TotalHigh += high;
                entry.TotalMedium += medium;
                entry.TotalLow += low;
                seenInThisLab.Add(topicKey);
            }

            foreach (var topicKey in seenInThisLab)
            {
                if (!acc[topicKey].LabNumbers.Contains(labNum))
                    acc[topicKey].LabNumbers.Add(labNum);
            }
        }

        return acc;
    }

    private static IEnumerable<string> FilterToAllowed(
        IEnumerable<string> topicKeys, IReadOnlySet<string> allowedTopics)
        => allowedTopics.Count == 0
            ? topicKeys
            : topicKeys.Where(t => allowedTopics.Contains(t));

    private static (string TopicKey, double Share, double AvgSeverity, double TrendContrib, List<int> AffectedStudents)
        ComputeGroupTopicMetrics(
            string topicKey,
            Dictionary<int, List<(int LabNum, IReadOnlyList<(string TopicKey, int High, int Medium, int Low)> Topics)>> byStudent,
            int totalActiveStudents)
    {
        var affectedStudents = new List<int>();
        double totalSeverity = 0;
        int studentsWithRecentIssue = 0;

        foreach (var (studentId, labData) in byStudent)
        {
            var studentTopicEntries = labData
                .SelectMany(ld => ld.Topics
                    .Where(t => t.TopicKey.Equals(topicKey, StringComparison.OrdinalIgnoreCase))
                    .Select(t => (ld.LabNum, t.High, t.Medium, t.Low)))
                .ToList();

            if (studentTopicEntries.Count == 0) continue;

            affectedStudents.Add(studentId);
            totalSeverity += studentTopicEntries.Sum(e => 3 * e.High + 2 * e.Medium + e.Low);

            var lastLabNum = labData.Count > 0 ? labData.Max(x => x.LabNum) : 0;
            if (studentTopicEntries.Any(e => e.LabNum == lastLabNum))
                studentsWithRecentIssue++;
        }

        var share = totalActiveStudents > 0 ? (double)affectedStudents.Count / totalActiveStudents : 0;
        var avgSeverity = affectedStudents.Count > 0 ? totalSeverity / affectedStudents.Count : 0;
        var trendContrib = affectedStudents.Count > 0 ? (double)studentsWithRecentIssue / affectedStudents.Count : 0;

        return (topicKey, share, avgSeverity, trendContrib, affectedStudents);
    }

    private static string BuildStudentExplainability(TopicAcc a, IList<int> affectedLabs, string trendLabel)
    {
        var labsList = affectedLabs.Count > 0
            ? "ЛР" + string.Join(", ЛР", affectedLabs)
            : "—";

        var parts = new List<string>();
        if (a.TotalHigh > 0) parts.Add($"{a.TotalHigh} критичных");
        if (a.TotalMedium > 0) parts.Add($"{a.TotalMedium} средних");
        if (a.TotalLow > 0) parts.Add($"{a.TotalLow} низких");
        var issueText = parts.Count > 0 ? string.Join(", ", parts) : "—";

        var trendText = trendLabel switch
        {
            "persistent" => "сохраняется в последних работах",
            "improving" => "не встречалась в последних работах",
            "new" => "появилась недавно",
            _ => "стабильная"
        };

        return $"Встречается в: {labsList}. Ошибок: {issueText}. Динамика: {trendText}.";
    }

    private static string BuildGroupExplainability(
        double share, int affectedCount, int totalActive, string trendLabel)
    {
        var pct = Math.Round(share * 100);
        var trend = trendLabel switch
        {
            "persistent" => "сохраняется у большинства",
            "partial" => "частично сохраняется",
            _ => "улучшается"
        };
        return $"{pct}% группы ({affectedCount}/{totalActive}) имеют ошибки по этой теме. Динамика: {trend}.";
    }

    private static IReadOnlyList<string> BuildActions(TopicWeaknessDto t)
    {
        var actions = new List<string>();
        if (t.HighCount > 0)
            actions.Add($"Устраните критичные ошибки категории «{t.TopicLabel}» в первую очередь");
        if (t.Recurrence > 1)
            actions.Add($"Повторите тему «{t.TopicLabel}» — ошибки встречались в {t.Recurrence} лабораторных");
        if (t.TrendLabel == "persistent")
            actions.Add("Пересмотрите подход к этой теме — ошибка системная");
        if (actions.Count == 0)
            actions.Add($"Обратите внимание на тему «{t.TopicLabel}» при подготовке к следующей работе");
        return actions;
    }

    private static string BuildSuccessCriteria(TopicWeaknessDto t)
        => t.HighCount > 0
            ? "Отсутствие критичных ошибок в этой категории в следующей работе"
            : "Снижение числа ошибок в этой категории до нуля";
}
