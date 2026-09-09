using System.Text;
using EducationAssistant.Application.Labs.Pipeline;
using EducationAssistant.Domain.Labs;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.InternalApi.AI;

public sealed class StudentRecommendationAgent : IStudentRecommendationAgent
{
    public string PromptVersion => "recommendation-2026-04-a";
    public string Model { get; }

    private readonly IChatClient _chat;
    private readonly LabAnalysisPipelineOptions _options;
    private readonly ILogger<StudentRecommendationAgent> _logger;

    private const string SystemPrompt = """
Ты пишешь обучающую обратную связь для студента по результатам уже выполненной проверки.
На вход — компактные факты проверки (issues, criteria) и метаданные работы.
На выход — ТОЛЬКО блок student_view.

ЧТО ВОЗВРАЩАТЬ:
{
  "student_view": {
    "overall_summary": "string (3-6 предложений)",
    "strengths": ["string"],
    "priority_actions": [
      {
        "action_id": "A1",
        "title": "string",
        "why_it_matters": "string (2-3 предложения)",
        "how_to_fix": ["string"],
        "effort": "S|M|L",
        "expected_result": "string",
        "links": [{"type": "issue_ref", "ref": "<существующий issue_id из входа>"}]
      }
    ],
    "code_feedback": {
      "summary": "string (2-4 предложения)",
      "recommendations": [
        {
          "rec_id": "C-1",
          "title": "string",
          "what_to_change": "string",
          "priority": "low|medium|high",
          "where": {"file": "...", "function": "...", "line": 0},
          "steps": ["string"],
          "example_before": "...",
          "example_after": "..."
        }
      ]
    },
    "report_feedback": {
      "summary": "string (2-4 предложения)",
      "recommendations": [
        {
          "rec_id": "R-1",
          "title": "string",
          "what_to_change": "string",
          "priority": "low|medium|high",
          "where": {"section": "...", "page": 0},
          "example_good": "..."
        }
      ]
    }
  }
}

ПРАВИЛА:
- НЕ добавляй новые проблемы, которых нет во входных issues. Все links.ref должны указывать на существующий issue_id.
- НЕ выставляй scores, points, percent.
- Если component=code — оставь report_feedback с пустыми summary/recommendations.
- Если component=report — оставь code_feedback с пустыми summary/recommendations.
- Если issues мало — пиши коротко. НЕ выдумывай проблемы ради объёма.
- priority_actions: 2–4 элемента, упорядоченные по убыванию severity.
- Тон: уважительный, обучающий, без оценок личности.

Верни строго JSON без обёрток, комментариев и markdown.
""";

    public StudentRecommendationAgent(
        [FromKeyedServices(AgentChatClientKeys.Recommendation)] IChatClient chat,
        IOptions<OpenAiOptions> openAi,
        IOptions<LabAnalysisPipelineOptions> options,
        ILogger<StudentRecommendationAgent> logger)
    {
        _chat = chat;
        _options = options.Value;
        _logger = logger;
        Model = openAi.Value.ResolveRecommendationModel();
    }

    public async Task<StudentRecommendationOutput> WriteAsync(StudentRecommendationInput input, CancellationToken ct)
    {
        var compact = BuildCompactFacts(input);
        var content = new List<AIContent>
        {
            new TextContent(compact),
        };

        var wire = await OpenAiAgentBase.CallJsonAsync<RecommendationWire>(
            _chat, SystemPrompt, content, _options, "recommendation_writer", _logger, ct);

        return wire.ToOutput(input.Component);
    }

    private string BuildCompactFacts(StudentRecommendationInput input)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Лабораторная работа №{input.Context.LabNumber}: {input.Context.LabTitle}");
        sb.AppendLine($"component={ComponentLabel(input.Component)}");
        if (!string.IsNullOrEmpty(input.StudentSummaryHint))
        {
            sb.AppendLine();
            sb.AppendLine("=== STUDENT SUMMARY HINT ===");
            sb.AppendLine(input.StudentSummaryHint);
        }
        sb.AppendLine();
        sb.AppendLine("=== ISSUES (compact, severity desc) ===");
        if (input.Issues.Count == 0) sb.AppendLine("(нет issues)");
        var issueChars = 0;
        foreach (var i in input.Issues)
        {
            var line = $"- [{i.Severity.ToUpperInvariant()}] {i.IssueId} domain={i.Domain} cat={i.Category} topic={i.TopicKey} | {i.Title} | ev: {i.EvidenceSummary}";
            if (issueChars + line.Length > _options.MaxReviewFactsCharsForRecommendations) break;
            sb.AppendLine(line);
            issueChars += line.Length;
        }

        sb.AppendLine();
        sb.AppendLine("=== CRITERIA STATUS ===");
        if (input.Criteria.Count == 0) sb.AppendLine("(критериев нет)");
        foreach (var c in input.Criteria)
        {
            sb.AppendLine($"- {c.CriterionId} ({c.Component}) [{c.Status}]: {c.Title}");
        }

        return sb.ToString();
    }

    private static string ComponentLabel(LabComponentType component)
        => component == LabComponentType.Code ? "code" : "report";

    internal sealed class RecommendationWire
    {
        public StudentViewWire? StudentView { get; set; }

        public StudentRecommendationOutput ToOutput(LabComponentType component)
        {
            var sv = StudentView ?? new StudentViewWire();
            return new StudentRecommendationOutput(
                sv.OverallSummary ?? string.Empty,
                sv.Strengths ?? new List<string>(),
                (sv.PriorityActions ?? []).Select(MapAction).ToList(),
                component != LabComponentType.Report
                    ? MapBlock(sv.CodeFeedback)
                    : null,
                component != LabComponentType.Code
                    ? MapBlock(sv.ReportFeedback)
                    : null);
        }

        private static PriorityActionDto MapAction(PriorityActionWire w) => new(
            w.ActionId ?? string.Empty,
            w.Title ?? string.Empty,
            w.WhyItMatters ?? string.Empty,
            w.HowToFix ?? new List<string>(),
            (w.Effort ?? "M").ToUpperInvariant() switch { "S" => "S", "L" => "L", _ => "M" },
            w.ExpectedResult ?? string.Empty,
            (w.Links ?? []).Select(l => new PriorityActionLink(l.Type ?? "issue_ref", l.Ref ?? string.Empty)).ToList());

        private static StudentFeedbackBlockDto? MapBlock(FeedbackBlockWire? w)
        {
            if (w is null) return null;
            return new StudentFeedbackBlockDto(
                w.Summary ?? string.Empty,
                (w.Recommendations ?? []).Select(MapReco).ToList());
        }

        private static FeedbackRecommendationDto MapReco(RecoWire w) => new(
            w.RecId ?? string.Empty,
            w.Title ?? string.Empty,
            w.WhatToChange ?? string.Empty,
            (w.Priority ?? "low").ToLowerInvariant(),
            w.Where?.File,
            w.Where?.Function,
            w.Where?.Line,
            w.Where?.Section,
            w.Where?.Page,
            w.ExampleBefore,
            w.ExampleAfter,
            w.ExampleGood,
            w.Steps ?? new List<string>());
    }

    internal sealed class StudentViewWire
    {
        public string? OverallSummary { get; set; }
        public List<string>? Strengths { get; set; }
        public List<PriorityActionWire>? PriorityActions { get; set; }
        public FeedbackBlockWire? CodeFeedback { get; set; }
        public FeedbackBlockWire? ReportFeedback { get; set; }
    }

    internal sealed class PriorityActionWire
    {
        public string? ActionId { get; set; }
        public string? Title { get; set; }
        public string? WhyItMatters { get; set; }
        public List<string>? HowToFix { get; set; }
        public string? Effort { get; set; }
        public string? ExpectedResult { get; set; }
        public List<LinkWire>? Links { get; set; }
    }

    internal sealed class LinkWire
    {
        public string? Type { get; set; }
        public string? Ref { get; set; }
    }

    internal sealed class FeedbackBlockWire
    {
        public string? Summary { get; set; }
        public List<RecoWire>? Recommendations { get; set; }
    }

    internal sealed class RecoWire
    {
        public string? RecId { get; set; }
        public string? Title { get; set; }
        public string? WhatToChange { get; set; }
        public string? Priority { get; set; }
        public WhereWire? Where { get; set; }
        public List<string>? Steps { get; set; }
        public string? ExampleBefore { get; set; }
        public string? ExampleAfter { get; set; }
        public string? ExampleGood { get; set; }
    }

    internal sealed class WhereWire
    {
        public string? File { get; set; }
        public string? Function { get; set; }
        public int? Line { get; set; }
        public string? Section { get; set; }
        public int? Page { get; set; }
    }
}
