using System.Text.Json;
using System.Text.Json.Nodes;
using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Labs.Pipeline;

public sealed record PipelineStageReport(string Name, string CacheStatus, string PromptVersion);

public static class FinalResultBuilder
{
    public const string SchemaVersion = "3.0";
    public const string PromptVersion = "lab-analysis-pipeline-2026-04-b";

    public static (string json, LabReviewDerivedMetrics metrics, string? documentTitle, DateTimeOffset analyzedAt) Build(
        LabRuntimeContext context,
        Artifact artifact,
        AggregatedReview aggregated,
        StudentRecommendationOutput? studentView,
        SuspicionAgentOutput? suspicion,
        IReadOnlyList<PipelineStageReport> stages,
        PipelineModels models)
    {
        var analyzedAt = DateTimeOffset.UtcNow;
        var componentLabel = context.Component == LabComponentType.Code ? "code" : "report";

        var meta = new JsonObject
        {
            ["schema_version"] = SchemaVersion,
            ["language"] = "ru",
            ["document_title"] = ExtractDocumentTitle(artifact),
            ["lab_number"] = context.LabNumber,
            ["lab_title"] = context.LabTitle,
            ["component"] = componentLabel,
            ["artifact_hash"] = artifact.ArtifactHash,
            ["normalized_artifact_hash"] = artifact.NormalizedArtifactHash,
            ["prompt_version"] = PromptVersion,
            // Composite kept for backwards compat with consumers reading meta.model;
            // structured per-agent breakdown lives in meta.models.
            ["model"] = models.Composite,
            ["models"] = new JsonObject
            {
                ["code_reviewer"] = models.CodeReviewer,
                ["report_reviewer"] = models.ReportReviewer,
                ["suspicion"] = models.Suspicion,
                ["recommendation"] = models.Recommendation,
            },
            ["analyzed_at_utc"] = analyzedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
        };

        // Student view — always present, may have empty blocks for the inactive component.
        var studentViewNode = BuildStudentView(studentView, context.Component);

        // Review block.
        var reviewNode = new JsonObject
        {
            ["criterion_results"] = ToCriteriaArray(aggregated.Criteria),
            ["issue_items"] = ToIssuesArray(aggregated.Issues, includeForStudent: true),
            ["code_observations"] = ToJsonNode(aggregated.CodeObservations) ?? new JsonObject(),
            ["report_observations"] = ToJsonNode(aggregated.ReportObservations) ?? new JsonObject(),
            ["testing_observations"] = ToJsonNode(aggregated.TestingObservations) ?? new JsonObject(),
            ["teacher_summary"] = ToJsonNode(aggregated.TeacherSummary) ?? new JsonObject(),
        };

        // Teacher view — suspicious_fragments only.
        var teacherView = new JsonObject
        {
            ["suspicious_fragments"] = ToFragmentsArray(suspicion?.Fragments),
        };

        // Pipeline meta — kept in RAW JSON, hidden from student UI.
        var pipelineNode = new JsonObject
        {
            ["stages"] = new JsonArray(stages
                .Select(s => (JsonNode)new JsonObject
                {
                    ["name"] = s.Name,
                    ["cache"] = s.CacheStatus,
                    ["prompt_version"] = s.PromptVersion,
                })
                .ToArray()),
        };

        var root = new JsonObject
        {
            ["meta"] = meta,
            ["student_view"] = studentViewNode,
            ["review"] = reviewNode,
            ["teacher_view"] = teacherView,
            ["pipeline"] = pipelineNode,
        };

        var json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = false });

        // Re-derive RecommendationsTotal from the actual student_view we just built.
        var recommendationsTotal = CountRecommendations(studentView);
        var metrics = aggregated.Metrics with { RecommendationsTotal = recommendationsTotal };

        return (json, metrics, meta["document_title"]?.GetValue<string>(), analyzedAt);
    }

    private static string? ExtractDocumentTitle(Artifact artifact)
    {
        var first = artifact.Manifest.FirstOrDefault(m => !m.Skipped);
        return first?.Path;
    }

    private static JsonObject BuildStudentView(StudentRecommendationOutput? sv, LabComponentType component)
    {
        if (sv is null)
        {
            return new JsonObject
            {
                ["overall_summary"] = string.Empty,
                ["strengths"] = new JsonArray(),
                ["priority_actions"] = new JsonArray(),
                ["report_feedback"] = component != LabComponentType.Code
                    ? new JsonObject { ["summary"] = string.Empty, ["recommendations"] = new JsonArray() }
                    : null,
                ["code_feedback"] = component != LabComponentType.Report
                    ? new JsonObject { ["summary"] = string.Empty, ["recommendations"] = new JsonArray() }
                    : null,
            };
        }

        var node = new JsonObject
        {
            ["overall_summary"] = sv.OverallSummary ?? string.Empty,
            ["strengths"] = new JsonArray((sv.Strengths ?? Array.Empty<string>())
                .Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
            ["priority_actions"] = new JsonArray((sv.PriorityActions ?? Array.Empty<PriorityActionDto>())
                .Select(p => (JsonNode)new JsonObject
                {
                    ["action_id"] = p.ActionId,
                    ["title"] = p.Title,
                    ["why_it_matters"] = p.WhyItMatters,
                    ["how_to_fix"] = new JsonArray((p.HowToFix ?? Array.Empty<string>())
                        .Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
                    ["effort"] = p.Effort,
                    ["expected_result"] = p.ExpectedResult,
                    ["links"] = new JsonArray((p.Links ?? Array.Empty<PriorityActionLink>())
                        .Select(l => (JsonNode)new JsonObject { ["type"] = l.Type, ["ref"] = l.Ref })
                        .ToArray()),
                }).ToArray()),
        };

        if (component != LabComponentType.Code)
        {
            node["report_feedback"] = ToFeedbackBlock(sv.ReportFeedback);
        }
        if (component != LabComponentType.Report)
        {
            node["code_feedback"] = ToFeedbackBlock(sv.CodeFeedback);
        }
        return node;
    }

    private static JsonObject ToFeedbackBlock(StudentFeedbackBlockDto? block)
    {
        if (block is null) return new JsonObject { ["summary"] = string.Empty, ["recommendations"] = new JsonArray() };
        return new JsonObject
        {
            ["summary"] = block.Summary ?? string.Empty,
            ["recommendations"] = new JsonArray((block.Recommendations ?? Array.Empty<FeedbackRecommendationDto>())
                .Select(r => (JsonNode)new JsonObject
                {
                    ["rec_id"] = r.RecId,
                    ["title"] = r.Title,
                    ["what_to_change"] = r.WhatToChange,
                    ["priority"] = r.Priority,
                    ["where"] = new JsonObject
                    {
                        ["file"] = r.File,
                        ["function"] = r.Function,
                        ["line"] = r.Line,
                        ["section"] = r.Section,
                        ["page"] = r.Page,
                    },
                    ["steps"] = new JsonArray((r.Steps ?? Array.Empty<string>())
                        .Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
                    ["example_before"] = r.ExampleBefore,
                    ["example_after"] = r.ExampleAfter,
                    ["example_good"] = r.ExampleGood,
                }).ToArray()),
        };
    }

    private static JsonArray ToCriteriaArray(IReadOnlyList<CriterionResultDto> criteria)
        => new(criteria.Select(c => (JsonNode)new JsonObject
        {
            ["criterion_id"] = c.CriterionId,
            ["title"] = c.Title,
            ["component"] = c.Component,
            ["status"] = c.Status,
            ["required"] = c.Required ?? false,
            ["evidence"] = ToEvidenceArray(c.Evidence),
            ["issue_ids"] = new JsonArray((c.IssueIds ?? Array.Empty<string>())
                .Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
            ["notes"] = c.Notes ?? string.Empty,
            ["student_visible"] = true,
        }).ToArray());

    private static JsonArray ToIssuesArray(IReadOnlyList<IssueDto> issues, bool includeForStudent)
        => new(issues.Select(i => (JsonNode)new JsonObject
        {
            ["issue_id"] = i.IssueId,
            ["domain"] = i.Domain,
            ["severity"] = i.Severity,
            ["category"] = i.Category,
            ["topic_key"] = i.TopicKey,
            ["title"] = i.Title,
            ["explanation"] = i.Explanation,
            ["evidence"] = ToEvidenceArray(i.Evidence),
            ["recommendation"] = i.Recommendation ?? string.Empty,
            ["student_visible"] = includeForStudent,
        }).ToArray());

    private static JsonArray ToEvidenceArray(IReadOnlyList<EvidenceDto>? evidence)
        => new((evidence ?? Array.Empty<EvidenceDto>())
            .Select(e => (JsonNode)new JsonObject
            {
                ["file"] = e.File,
                ["function"] = e.Function,
                ["line_start"] = e.LineStart,
                ["line_end"] = e.LineEnd,
                ["section"] = e.Section,
                ["page"] = e.Page,
                ["quote"] = e.Quote,
            }).ToArray());

    private static JsonArray ToFragmentsArray(IReadOnlyList<SuspicionFragmentDto>? fragments)
    {
        if (fragments is null || fragments.Count == 0) return new JsonArray();
        return new JsonArray(fragments.Select(f => (JsonNode)new JsonObject
        {
            ["type"] = f.Type,
            ["category"] = f.Category,
            ["confidence_level"] = f.ConfidenceLevel,
            ["signals"] = new JsonArray((f.Signals ?? Array.Empty<string>())
                .Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
            ["reason"] = f.Reason,
            ["excerpt"] = f.Excerpt,
            ["location"] = new JsonObject
            {
                ["file"] = f.File,
                ["function"] = f.Function,
                ["line_start"] = f.LineStart,
                ["line_end"] = f.LineEnd,
                ["section"] = f.Section,
                ["page"] = f.Page,
            },
            ["teacher_questions"] = new JsonArray((f.TeacherQuestions ?? Array.Empty<string>())
                .Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()),
        }).ToArray());
    }

    private static JsonNode? ToJsonNode(object? value)
    {
        if (value is null) return null;
        if (value is JsonNode node) return node.DeepClone();
        if (value is JsonElement je) return JsonNode.Parse(je.GetRawText());
        var text = JsonSerializer.Serialize(value);
        return JsonNode.Parse(text);
    }

    // Counts only entries the UI labels as "Рекомендации" (code_feedback + report_feedback
    // recommendations). priority_actions are rendered in their own "Приоритетные действия"
    // section with an independent badge, so including them here would double-count and make
    // the top-level recommendations badge disagree with the per-section counts.
    private static int CountRecommendations(StudentRecommendationOutput? sv)
    {
        if (sv is null) return 0;
        var n = sv.CodeFeedback?.Recommendations?.Count ?? 0;
        n += sv.ReportFeedback?.Recommendations?.Count ?? 0;
        return n;
    }
}
