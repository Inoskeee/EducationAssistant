using System.Text;
using System.Text.Json;
using EducationAssistant.Application.Labs.Pipeline;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.InternalApi.AI;

public sealed class CodeReviewAgent : ICodeReviewAgent
{
    public string PromptVersion => "code-reviewer-2026-04-c";
    public string Model { get; }

    private readonly IChatClient _chat;
    private readonly LabAnalysisPipelineOptions _options;
    private readonly ILogger<CodeReviewAgent> _logger;

    private const string SystemPrompt = """
Ты опытный преподаватель программирования, проверяющий ИСХОДНЫЙ КОД студента (component=code).
Твоя задача — найти конкретные дефекты и проставить статус критериев из рубрики.

ЧТО ВОЗВРАЩАТЬ — ТОЛЬКО блок review:
{
  "review": {
    "criterion_results": [...],
    "issue_items": [...],
    "code_observations": {...},
    "testing_observations": {...},
    "teacher_summary": {"strengths": [], "weaknesses": [], "next_topics_to_reteach": [], "risk_flags": []}
  }
}

СТРОГИЕ ЗАПРЕТЫ:
- Никаких scores, points, percent, weight, quality в любом поле.
- Никаких student_view и teacher_view — этот агент их не пишет.
- Никаких советов студенту вне поля issue_items[].recommendation (короткое, 1 предложение).
- Никаких упоминаний отчёта/доклада — это код, отчёт проверяется отдельно.
- ОЦЕНИВАЙ ТОЛЬКО код. Игнорируй любые critierion с component=report (даже если такой попал в контекст по ошибке) — не включай его в criterion_results, не выписывай по нему issue_items, не упоминай в teacher_summary. В criterion_results возвращай только критерии с component=code или component=both.

issue_items: каждый элемент:
{
  "domain": "code|testing",
  "severity": "low|medium|high",
  "category": "logic|architecture|style|testing|docs|formatting|security|performance|naming|other",
  "topic_key": "<machine-key, например: off_by_one, deep_nesting, naming_pascal_case>",
  "title": "string (1 строка)",
  "explanation": "string (2-4 предложения, по делу)",
  "evidence": [{"file": "...", "function": "...", "line_start": 0, "line_end": 0, "quote": "..."}],
  "recommendation": "string (1 предложение, что сделать)"
}

ЧЕК-ЛИСТ (каждый дефект — отдельный issue_item):
1. Граничные условия — off-by-one, пустые входы, нулевые значения.
2. Сложность методов и ветвлений — глубокая вложенность, длинные функции.
3. Дублирование кода.
4. Именование (нарушение конвенции, числовые суффиксы, однобуквенные имена вне счётчиков).
5. Единообразие форматирования.
6. Обработка ошибок и nil/null.
7. Тесты и покрытие.

criterion_results: если в контексте есть РУБРИКА — для каждого criterion_id из рубрики верни объект:
{
  "criterion_id": "...",
  "title": "...",
  "component": "code|report|both",
  "status": "met|partial|missing|not_applicable|unknown",
  "evidence": [...],
  "issue_ids": ["..."],
  "notes": "<обязательное поле, см. ниже>"
}
Если рубрики нет — верни пустой массив.

ПОЛЕ notes ОБЯЗАТЕЛЬНО для каждого критерия (1-3 предложения, по делу, без воды).
В UI оно показывается студенту как развёрнутый комментарий к статусу:
- status=met → что именно реализовано: какие файлы/функции/механизмы это подтверждают.
  Пример: «Класс OrderService инкапсулирует логику оформления заказа, в OrderRepository
  корректно используется параметризованный SQL-запрос (OrderRepository.cs:42)».
- status=partial → что сделано И чего не хватает (обе части обязательны), как именно доделать.
  Пример: «Реализовано чтение из файла, но не обрабатывается случай пустого ввода —
  в Reader.Parse (Reader.cs:18) добавь проверку на null/whitespace перед split».
- status=missing → что конкретно не реализовано и где это ожидалось (файл/слой/функция).
  Пример: «Юнит-тесты для CalculatorService отсутствуют — нет ни одного файла под tests/».
- status=not_applicable → объясни, почему критерий не применим именно к этой работе
  (а не «критерий не применим» — это не объяснение).
- status=unknown → объясни, чего не хватило для оценки (нет файла, нет упоминания и т.п.).
Запрещено: общие фразы типа «всё хорошо», «выполнено», «нужно доработать» без конкретики.
Запрещено повторять title критерия в notes — пиши то, что добавляет смысл.

evidence обязателен для severity=high|medium. Заполняй file/line_start/line_end/quote из код-артефакта
с пронумерованными строками. Цитата quote — это короткий фрагмент исходника, без вымышленного.

teacher_summary: краткие нейтральные тезисы для преподавателя (по 1-3 пункта на массив).

Верни строго JSON без обёрток, комментариев и markdown.
""";

    public CodeReviewAgent(
        [FromKeyedServices(AgentChatClientKeys.CodeReviewer)] IChatClient chat,
        IOptions<OpenAiOptions> openAi,
        IOptions<LabAnalysisPipelineOptions> options,
        ILogger<CodeReviewAgent> logger)
    {
        _chat = chat;
        _options = options.Value;
        _logger = logger;
        Model = openAi.Value.ResolveCodeReviewerModel();
    }

    public async Task<ReviewAgentOutput> ReviewAsync(ReviewAgentInput input, CancellationToken ct)
    {
        var content = new List<AIContent>();
        var contextText = AgentContextBuilder.BuildContext(input.Context, componentFilter: "code");
        if (!string.IsNullOrEmpty(contextText))
            content.Add(new TextContent(contextText));

        var codeText = input.Artifact.CodeText ?? "[пусто]";
        content.Add(new TextContent("=== ИСХОДНЫЙ КОД (с номерами строк) ===\n" + codeText));

        var manifestText = BuildManifestText(input.Artifact);
        content.Add(new TextContent(manifestText));

        var wire = await OpenAiAgentBase.CallJsonAsync<ReviewWire>(
            _chat, SystemPrompt, content, _options, "code_reviewer", _logger, ct);

        return wire.ToOutput();
    }

    private static string BuildManifestText(Artifact artifact)
    {
        var sb = new StringBuilder("=== MANIFEST ===\n");
        foreach (var f in artifact.Manifest)
        {
            sb.Append(f.Skipped ? "[skip] " : "       ")
              .Append(f.Path).Append("  ").Append(f.SizeBytes).Append("B  L").Append(f.LineCount);
            if (f.Skipped) sb.Append("  (").Append(f.SkipReason).Append(')');
            sb.Append('\n');
        }
        return sb.ToString();
    }

    // ── Wire format mirrors review block 1:1, then converts to typed DTOs. ───
    internal sealed class ReviewWire
    {
        public ReviewBlock? Review { get; set; }

        public ReviewAgentOutput ToOutput()
        {
            var r = Review ?? new ReviewBlock();
            return new ReviewAgentOutput(
                (r.CriterionResults ?? []).Select(WireConverters.ToCriterion).ToList(),
                (r.IssueItems ?? []).Select(WireConverters.ToIssue).ToList(),
                r.CodeObservations,
                r.ReportObservations,
                r.TestingObservations,
                r.TeacherSummary);
        }
    }
}

internal sealed class ReviewBlock
{
    public List<CriterionWire>? CriterionResults { get; set; }
    public List<IssueWire>? IssueItems { get; set; }
    public JsonElement? CodeObservations { get; set; }
    public JsonElement? ReportObservations { get; set; }
    public JsonElement? TestingObservations { get; set; }
    public JsonElement? TeacherSummary { get; set; }
}

internal sealed class IssueWire
{
    public string? IssueId { get; set; }
    public string? Domain { get; set; }
    public string? Severity { get; set; }
    public string? Category { get; set; }
    public string? TopicKey { get; set; }
    public string? Title { get; set; }
    public string? Explanation { get; set; }
    public List<EvidenceWire>? Evidence { get; set; }
    public string? Recommendation { get; set; }
}

internal sealed class CriterionWire
{
    public string? CriterionId { get; set; }
    public string? Title { get; set; }
    public string? Component { get; set; }
    public string? Status { get; set; }
    public bool? Required { get; set; }
    public List<EvidenceWire>? Evidence { get; set; }
    public List<string>? IssueIds { get; set; }
    public string? Notes { get; set; }
}

internal sealed class EvidenceWire
{
    public string? File { get; set; }
    public string? Function { get; set; }
    public int? LineStart { get; set; }
    public int? LineEnd { get; set; }
    public string? Section { get; set; }
    public int? Page { get; set; }
    public string? Quote { get; set; }
}

internal static class WireConverters
{
    public static IssueDto ToIssue(IssueWire w) => new(
        w.IssueId,
        w.Domain ?? "code",
        w.Severity ?? "low",
        w.Category ?? "other",
        w.TopicKey ?? "general",
        w.Title ?? string.Empty,
        w.Explanation ?? string.Empty,
        (w.Evidence ?? []).Select(ToEvidence).ToList(),
        w.Recommendation);

    public static CriterionResultDto ToCriterion(CriterionWire w) => new(
        w.CriterionId ?? string.Empty,
        w.Title ?? string.Empty,
        w.Component ?? "both",
        w.Status ?? "unknown",
        w.Required,
        (w.Evidence ?? []).Select(ToEvidence).ToList(),
        w.IssueIds ?? new List<string>(),
        w.Notes);

    public static EvidenceDto ToEvidence(EvidenceWire w) => new(
        w.File, w.Function, w.LineStart, w.LineEnd, w.Section, w.Page, w.Quote);
}
