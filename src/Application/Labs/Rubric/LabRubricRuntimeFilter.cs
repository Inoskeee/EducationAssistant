using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs.Rubric;

/// <summary>
/// Strips disabled criteria from the stored rubric JSON before it reaches the AI.
/// On parse failure, returns the original JSON and logs a warning so a malformed
/// rubric never breaks analysis.
/// </summary>
public static class LabRubricRuntimeFilter
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Returns the effective rubric JSON: disabled criteria removed, the <c>enabled</c>
    /// flag stripped from surviving entries (AI doesn't need it).
    /// </summary>
    public static string? FilterEnabledCriteria(string? rubricJson, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(rubricJson)) return rubricJson;

        try
        {
            var node = JsonNode.Parse(rubricJson);
            if (node is not JsonObject root) return rubricJson;

            if (root["criteria"] is JsonArray arr)
            {
                var filtered = new JsonArray();
                foreach (var item in arr)
                {
                    if (item is not JsonObject obj) continue;
                    var enabled = true;
                    if (obj["enabled"] is JsonValue v && v.TryGetValue<bool>(out var b))
                        enabled = b;
                    if (!enabled) continue;
                    var clone = (JsonObject)obj.DeepClone();
                    clone.Remove("enabled");
                    filtered.Add(clone);
                }
                root["criteria"] = filtered;
            }

            return root.ToJsonString(WriteOptions);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "LabRubricRuntimeFilter: failed to filter rubric JSON, falling back to raw input");
            return rubricJson;
        }
    }

    /// <summary>
    /// Returns a rubric JSON projection that contains only entries relevant to a given
    /// review component. <paramref name="component"/> must be <c>"code"</c> or <c>"report"</c>;
    /// other values (or null) are no-ops and return the input unchanged. Filtering rules:
    /// criteria/forbidden_or_wrong_patterns with component=other are dropped (entries without
    /// a component or with component=both are kept); testing_requirements drop when target=report;
    /// report_requirements drop when target=code. On any parse failure the original JSON is returned.
    /// </summary>
    public static string? FilterByComponent(string? rubricJson, string? component, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(rubricJson)) return rubricJson;
        if (component is not ("code" or "report")) return rubricJson;

        try
        {
            var node = JsonNode.Parse(rubricJson);
            if (node is not JsonObject root) return rubricJson;

            FilterComponentArray(root, "criteria", component);
            FilterComponentArray(root, "forbidden_or_wrong_patterns", component);

            // testing_requirements describe the testing of code; irrelevant for the report reviewer.
            if (component == "report") root.Remove("testing_requirements");
            // report_requirements describe the structure/content of the report; irrelevant for the code reviewer.
            if (component == "code") root.Remove("report_requirements");

            return root.ToJsonString(WriteOptions);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "LabRubricRuntimeFilter: failed to filter rubric by component, falling back to raw input");
            return rubricJson;
        }
    }

    private static void FilterComponentArray(JsonObject root, string key, string targetComponent)
    {
        if (root[key] is not JsonArray arr) return;
        var filtered = new JsonArray();
        foreach (var item in arr)
        {
            if (item is not JsonObject obj) continue;
            var entryComponent = obj["component"] is JsonValue cv && cv.TryGetValue<string>(out var s)
                ? s.Trim().ToLowerInvariant()
                : null;
            // Keep entries whose component matches the target, are "both", or are unspecified.
            if (entryComponent is null || entryComponent == "both" || entryComponent == targetComponent)
            {
                filtered.Add(obj.DeepClone());
            }
        }
        root[key] = filtered;
    }
}
