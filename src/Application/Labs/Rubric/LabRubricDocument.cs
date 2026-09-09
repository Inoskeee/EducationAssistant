using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EducationAssistant.Application.Labs.Rubric;

/// <summary>
/// Snake_case JSON parser/serializer for the editable lab rubric.
/// Tolerates legacy JSON (missing <c>enabled</c> defaults to <c>true</c>) and
/// emits canonical snake_case JSON identical to the AI compiler output.
/// </summary>
public static class LabRubricDocument
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Parses the AI/teacher rubric JSON into a typed DTO. Throws <see cref="JsonException"/> on malformed JSON.</summary>
    public static LabRubricDto Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new JsonException("Rubric JSON is empty.");

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Rubric root must be a JSON object.");

        var identity = ParseIdentity(root);
        var criteria = ParseCriteria(root);
        var forbidden = ParseForbidden(root);
        var testing = ReadStringArray(root, "testing_requirements");
        var reportReqs = ReadStringArray(root, "report_requirements");
        var variant = ReadString(root, "variant_rules");
        var criticalFail = ReadStringArray(root, "critical_fail_conditions");
        var grading = ReadString(root, "teacher_grading_note");

        return new LabRubricDto(identity, criteria, forbidden, testing, reportReqs, variant, criticalFail, grading);
    }

    /// <summary>Serializes the DTO back to canonical snake_case JSON.</summary>
    public static string Serialize(LabRubricDto rubric)
    {
        var root = new JsonObject
        {
            ["lab_identity"] = new JsonObject
            {
                ["number"] = rubric.LabIdentity.Number,
                ["title"] = rubric.LabIdentity.Title,
                ["topic"] = rubric.LabIdentity.Topic,
            },
            ["criteria"] = new JsonArray(rubric.Criteria
                .Select(c => (JsonNode)new JsonObject
                {
                    ["criterion_id"] = c.CriterionId,
                    ["enabled"] = c.Enabled,
                    ["component"] = c.Component,
                    ["title"] = c.Title,
                    ["description"] = c.Description,
                    ["required"] = c.Required,
                    ["severity_if_missing"] = c.SeverityIfMissing,
                    ["evidence_expectation"] = c.EvidenceExpectation,
                })
                .ToArray()),
            ["forbidden_or_wrong_patterns"] = new JsonArray(rubric.ForbiddenOrWrongPatterns
                .Select(p => (JsonNode)new JsonObject
                {
                    ["pattern_id"] = p.PatternId,
                    ["component"] = p.Component,
                    ["title"] = p.Title,
                    ["severity"] = p.Severity,
                    ["description"] = p.Description,
                })
                .ToArray()),
            ["testing_requirements"] = new JsonArray(rubric.TestingRequirements.Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
            ["report_requirements"] = new JsonArray(rubric.ReportRequirements.Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
            ["variant_rules"] = rubric.VariantRules,
            ["critical_fail_conditions"] = new JsonArray(rubric.CriticalFailConditions.Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
            ["teacher_grading_note"] = rubric.TeacherGradingNote,
        };

        return root.ToJsonString(WriteOptions);
    }

    /// <summary>SHA-256 hex digest of canonical JSON; used to invalidate cache after manual edits.</summary>
    public static string ComputeContentHash(string canonicalJson)
    {
        var bytes = Encoding.UTF8.GetBytes(canonicalJson);
        var hash = SHA256.HashData(bytes);
        var sb = new StringBuilder(hash.Length * 2);
        foreach (var b in hash) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    // ── Internal parsing helpers ──────────────────────────────────────────────

    private static RubricLabIdentityDto ParseIdentity(JsonElement root)
    {
        if (!root.TryGetProperty("lab_identity", out var el) || el.ValueKind != JsonValueKind.Object)
            return new RubricLabIdentityDto(0, string.Empty, null);

        var number = el.TryGetProperty("number", out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out var i) ? i : 0;
        var title = ReadString(el, "title") ?? string.Empty;
        var topic = ReadString(el, "topic");
        return new RubricLabIdentityDto(number, title, topic);
    }

    private static List<RubricCriterionDto> ParseCriteria(JsonElement root)
    {
        var list = new List<RubricCriterionDto>();
        if (!root.TryGetProperty("criteria", out var arr) || arr.ValueKind != JsonValueKind.Array) return list;

        foreach (var c in arr.EnumerateArray())
        {
            if (c.ValueKind != JsonValueKind.Object) continue;
            list.Add(new RubricCriterionDto(
                CriterionId: ReadString(c, "criterion_id") ?? string.Empty,
                Enabled: ReadBoolDefault(c, "enabled", true),
                Component: ReadString(c, "component") ?? "both",
                Title: ReadString(c, "title") ?? string.Empty,
                Description: ReadString(c, "description") ?? string.Empty,
                Required: ReadBoolDefault(c, "required", true),
                SeverityIfMissing: ReadString(c, "severity_if_missing") ?? "medium",
                EvidenceExpectation: ReadString(c, "evidence_expectation") ?? string.Empty));
        }
        return list;
    }

    private static List<RubricForbiddenPatternDto> ParseForbidden(JsonElement root)
    {
        var list = new List<RubricForbiddenPatternDto>();
        if (!root.TryGetProperty("forbidden_or_wrong_patterns", out var arr) || arr.ValueKind != JsonValueKind.Array) return list;

        foreach (var p in arr.EnumerateArray())
        {
            if (p.ValueKind != JsonValueKind.Object) continue;
            list.Add(new RubricForbiddenPatternDto(
                PatternId: ReadString(p, "pattern_id") ?? string.Empty,
                Component: ReadString(p, "component") ?? "both",
                Title: ReadString(p, "title") ?? string.Empty,
                Severity: ReadString(p, "severity") ?? "medium",
                Description: ReadString(p, "description") ?? string.Empty));
        }
        return list;
    }

    private static string? ReadString(JsonElement el, string name)
        => el.ValueKind == JsonValueKind.Object
           && el.TryGetProperty(name, out var v)
           && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static bool ReadBoolDefault(JsonElement el, string name, bool defaultValue)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(name, out var v))
            return defaultValue;
        return v.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => defaultValue,
        };
    }

    private static IReadOnlyList<string> ReadStringArray(JsonElement el, string name)
    {
        if (el.ValueKind != JsonValueKind.Object) return Array.Empty<string>();
        if (!el.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array) return Array.Empty<string>();
        var list = new List<string>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } s)
                list.Add(s);
        }
        return list;
    }
}
