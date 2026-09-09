using System.Text;
using EducationAssistant.Application.Labs.Pipeline;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.InternalApi.AI;

public sealed class ReportReviewAgent : IReportReviewAgent
{
    public string PromptVersion => "report-reviewer-2026-04-c";
    public string Model { get; }

    private readonly IChatClient _chat;
    private readonly LabAnalysisPipelineOptions _options;
    private readonly ILogger<ReportReviewAgent> _logger;

    private const string SystemPrompt = """
Ты профессиональный рецензент студенческого ОТЧЁТА (component=report).
Твоя задача — оценить структуру, полноту, тестовые сценарии и выводы.

ЧТО ВОЗВРАЩАТЬ — ТОЛЬКО блок review:
{
  "review": {
    "criterion_results": [...],
    "issue_items": [...],
    "report_observations": {"sections": [...]},
    "testing_observations": {...},
    "teacher_summary": {"strengths": [], "weaknesses": [], "next_topics_to_reteach": [], "risk_flags": []}
  }
}

СТРОГИЕ ЗАПРЕТЫ:
- Никаких scores, points, percent, weight, quality.
- Никаких student_view и teacher_view — этот агент их не пишет.
- Никаких советов студенту вне поля issue_items[].recommendation.
- Не оценивай отсутствие исходного кода — это отдельный компонент.
- ОЦЕНИВАЙ ТОЛЬКО отчёт. Игнорируй любые criterion с component=code (даже если такой попал в контекст по ошибке) — не включай его в criterion_results, не выписывай по нему issue_items, не упоминай в teacher_summary. В criterion_results возвращай только критерии с component=report или component=both.

issue_items: каждый элемент:
{
  "domain": "report|testing",
  "severity": "low|medium|high",
  "category": "structure|docs|testing|completeness|formatting|conclusions|other",
  "topic_key": "<machine-key>",
  "title": "string (1 строка)",
  "explanation": "string (2-4 предложения)",
  "evidence": [{"section": "...", "page": 0, "quote": "..."}],
  "recommendation": "string (1 предложение)"
}

ЧЕК-ЛИСТ для отчёта:
1. Постановка задачи.
2. Описание алгоритма / блок-схема / псевдокод.
3. Листинг кода в отчёте (если требуется рубрикой).
4. Тестирование — формат «вход → ожидаемый выход», граничные значения.
5. Выводы и анализ.
6. Структура и единообразие изложения.

evidence обязателен для severity=high|medium. Заполняй section/page/quote, никаких выдуманных цитат.

criterion_results: если в контексте есть РУБРИКА — для каждого criterion_id из рубрики верни объект:
{
  "criterion_id": "...",
  "title": "...",
  "component": "code|report|both",
  "status": "met|partial|missing|not_applicable|unknown",
  "evidence": [{"section": "...", "page": 0, "quote": "..."}],
  "issue_ids": ["..."],
  "notes": "<обязательное поле, см. ниже>"
}
Если рубрики нет — верни пустой массив.

ПОЛЕ notes ОБЯЗАТЕЛЬНО для каждого критерия (1-3 предложения, по делу, без воды).
В UI оно показывается студенту как развёрнутый комментарий к статусу:
- status=met → что именно раскрыто в отчёте: какой раздел/страница/формулировка это подтверждают.
  Пример: «В разделе "Тестирование" приведены 5 кейсов с граничными значениями (с. 7),
  включая пустой ввод и максимальную длину строки».
- status=partial → что раскрыто И чего не хватает (обе части обязательны), как именно доделать.
  Пример: «Алгоритм описан словесно, но блок-схема отсутствует — добавь её в раздел
  "Описание алгоритма" между шагами разбора входа и подсчёта результата».
- status=missing → что именно не раскрыто и в каком разделе это ожидалось.
  Пример: «Раздел "Выводы" содержит только перефразирование задания, нет анализа
  результатов тестов и ограничений алгоритма».
- status=not_applicable → объясни, почему критерий не применим именно к этой работе
  (а не «критерий не применим» — это не объяснение).
- status=unknown → объясни, чего не хватило для оценки (нет раздела, нет ссылки и т.п.).
Запрещено: общие фразы типа «всё хорошо», «выполнено», «нужно доработать» без конкретики.
Запрещено повторять title критерия в notes — пиши то, что добавляет смысл.

Верни строго JSON без обёрток, комментариев и markdown.
""";

    public ReportReviewAgent(
        [FromKeyedServices(AgentChatClientKeys.ReportReviewer)] IChatClient chat,
        IOptions<OpenAiOptions> openAi,
        IOptions<LabAnalysisPipelineOptions> options,
        ILogger<ReportReviewAgent> logger)
    {
        _chat = chat;
        _options = options.Value;
        _logger = logger;
        Model = openAi.Value.ResolveReportReviewerModel();
    }

    public async Task<ReviewAgentOutput> ReviewAsync(ReviewAgentInput input, CancellationToken ct)
    {
        var content = new List<AIContent>();
        var contextText = AgentContextBuilder.BuildContext(input.Context, componentFilter: "report");
        if (!string.IsNullOrEmpty(contextText))
            content.Add(new TextContent(contextText));

        if (input.Artifact.IsBinaryPdf && input.Artifact.PdfBytes is { } pdfBytes)
        {
            content.Add(new TextContent("=== ОТЧЁТ (PDF) ==="));
            content.Add(new DataContent(pdfBytes, ArtifactPreprocessor.MediaTypePdf));
        }
        else if (input.Artifact.ReportText is { Length: > 0 } text)
        {
            content.Add(new TextContent("=== ТЕКСТ ОТЧЁТА ===\n" + text));
        }
        else
        {
            content.Add(new TextContent("=== ОТЧЁТ ===\n[текст отсутствует]"));
        }

        var manifestText = BuildManifestText(input.Artifact);
        content.Add(new TextContent(manifestText));

        var wire = await OpenAiAgentBase.CallJsonAsync<CodeReviewAgent.ReviewWire>(
            _chat, SystemPrompt, content, _options, "report_reviewer", _logger, ct);

        return wire.ToOutput();
    }

    private static string BuildManifestText(Artifact artifact)
    {
        var sb = new StringBuilder("=== MANIFEST ===\n");
        foreach (var f in artifact.Manifest)
        {
            sb.Append(f.Path).Append(" (").Append(f.SizeBytes).Append("B)").Append('\n');
        }
        return sb.ToString();
    }
}
