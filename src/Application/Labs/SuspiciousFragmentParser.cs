using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs;

// Reason codes — string constants so they flow into API and logs without mapping
public static class SuspiciousFragmentReasonCodes
{
    public const string OkWithFragments              = "ok_with_fragments";
    public const string OkEmptyModelOutput           = "ok_empty_model_output";
    public const string EmptyAfterThreshold          = "empty_after_threshold";
    public const string ParseErrorTeacherViewMissing = "parse_error_teacher_view_missing";
    public const string ParseError                   = "parse_error";
    public const string DetectionDisabled            = "detection_disabled";
}

public sealed record SuspiciousFragmentParseResult(
    IReadOnlyList<ParsedSuspiciousFragment> Fragments,
    string ReasonCode,
    int RawCount,
    int ParsedCount);

/// <summary>
/// Parses suspicious fragments out of a v3.0 result JSON produced by
/// <c>FinalResultBuilder</c>. The shape is fixed and known —
/// <c>teacher_view.suspicious_fragments[]</c> at the root, each with
/// <c>confidence_level</c>, <c>signals</c>, <c>location</c>, <c>teacher_questions</c>.
/// </summary>
public static class SuspiciousFragmentParser
{
    private const int MaxExcerptLength      = 5000;
    private const int MaxReasonLength       = 2000;
    private const int MaxCategoryLength     = 100;
    private const int MaxFragmentTypeLength = 10;

    /// <summary>
    /// Maps the categorical confidence level to a numeric value.
    /// Used only for stable sorting and threshold filtering — UI must use the level itself.
    /// </summary>
    public static decimal LevelToNumeric(string level) => level switch
    {
        "high"   => 0.88m,
        "medium" => 0.72m,
        _        => 0.60m,
    };

    public static SuspiciousFragmentParseResult Parse(
        string json,
        double threshold,
        int maxCount,
        ILogger logger)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("teacher_view", out var teacherView)
                || teacherView.ValueKind != JsonValueKind.Object)
            {
                logger.LogInformation(
                    "SuspiciousFragmentParser: teacher_view block missing — reason={Reason}",
                    SuspiciousFragmentReasonCodes.ParseErrorTeacherViewMissing);
                return new([], SuspiciousFragmentReasonCodes.ParseErrorTeacherViewMissing, 0, 0);
            }

            if (!teacherView.TryGetProperty("suspicious_fragments", out var fragmentsEl)
                || fragmentsEl.ValueKind != JsonValueKind.Array)
            {
                return new([], SuspiciousFragmentReasonCodes.OkEmptyModelOutput, 0, 0);
            }

            var rawCount = 0;
            var parsed = new List<ParsedSuspiciousFragment>();

            foreach (var el in fragmentsEl.EnumerateArray())
            {
                rawCount++;
                try
                {
                    var fragment = ParseFragment(el);
                    if (fragment is null) continue;
                    parsed.Add(fragment);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex,
                        "SuspiciousFragmentParser: element {Index} skipped due to parse error", rawCount);
                }
            }

            if (rawCount == 0)
                return new([], SuspiciousFragmentReasonCodes.OkEmptyModelOutput, 0, 0);

            var aboveThreshold = parsed.Where(f => (double)f.Confidence >= threshold).ToList();

            if (aboveThreshold.Count == 0 && parsed.Count > 0)
            {
                logger.LogInformation(
                    "SuspiciousFragmentParser: {ParsedCount} parsed but all below threshold {Threshold:F2}",
                    parsed.Count, threshold);
                return new([], SuspiciousFragmentReasonCodes.EmptyAfterThreshold, rawCount, parsed.Count);
            }

            var final = aboveThreshold
                .OrderByDescending(f => f.Confidence)
                .ThenBy(f => f.FilePath ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(f => f.LineStart ?? 0)
                .Take(maxCount)
                .ToList();

            logger.LogInformation(
                "SuspiciousFragmentParser: raw={Raw} parsed={Parsed} aboveThreshold={Above} saved={Saved}",
                rawCount, parsed.Count, aboveThreshold.Count, final.Count);

            return new(final, SuspiciousFragmentReasonCodes.OkWithFragments, rawCount, parsed.Count);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "SuspiciousFragmentParser: JSON parse error");
            return new([], SuspiciousFragmentReasonCodes.ParseError, 0, 0);
        }
    }

    private static ParsedSuspiciousFragment? ParseFragment(JsonElement el)
    {
        var level = NormalizeLevel(GetString(el, "confidence_level"));
        if (level is null) return null;

        var confidence = LevelToNumeric(level);

        var type     = Truncate(GetString(el, "type")     ?? "code",        MaxFragmentTypeLength);
        var category = Truncate(GetString(el, "category") ?? string.Empty,  MaxCategoryLength);
        var reason   = Truncate(GetString(el, "reason")   ?? string.Empty,  MaxReasonLength);
        var excerpt  = Truncate(GetString(el, "excerpt")  ?? string.Empty,  MaxExcerptLength);

        string? filePath = null, functionName = null, section = null;
        int? lineStart = null, lineEnd = null, page = null;

        if (el.TryGetProperty("location", out var loc) && loc.ValueKind == JsonValueKind.Object)
        {
            filePath     = GetString(loc, "file");
            functionName = GetString(loc, "function");
            lineStart    = GetInt(loc, "line_start");
            lineEnd      = GetInt(loc, "line_end");
            section      = GetString(loc, "section");
            page         = GetInt(loc, "page");
        }

        return new ParsedSuspiciousFragment(
            type, category, level, confidence, reason, excerpt,
            filePath, functionName, lineStart, lineEnd, section, page,
            ReadStringArray(el, "teacher_questions"),
            ReadStringArray(el, "signals"));
    }

    private static string? NormalizeLevel(string? level)
        => level?.ToLowerInvariant() switch
        {
            "high" => "high",
            "medium" => "medium",
            "low" => "low",
            _ => null,
        };

    private static IReadOnlyList<string>? ReadStringArray(JsonElement el, string propertyName)
    {
        if (!el.TryGetProperty(propertyName, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return null;

        var items = new List<string>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } s && !string.IsNullOrWhiteSpace(s))
                items.Add(s);
        }
        return items.Count > 0 ? items : null;
    }

    private static string? GetString(JsonElement el, string property)
        => el.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static int? GetInt(JsonElement el, string property)
        => el.TryGetProperty(property, out var v)
            && v.ValueKind == JsonValueKind.Number
            && v.TryGetInt32(out var i)
                ? i
                : null;

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}

public sealed record ParsedSuspiciousFragment(
    string FragmentType,
    string Category,
    string ConfidenceLevel,
    decimal Confidence,
    string Reason,
    string Excerpt,
    string? FilePath,
    string? FunctionName,
    int? LineStart,
    int? LineEnd,
    string? Section,
    int? Page,
    IReadOnlyList<string>? TeacherQuestions,
    IReadOnlyList<string>? Signals);
