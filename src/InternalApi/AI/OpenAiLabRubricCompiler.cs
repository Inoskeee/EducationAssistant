using DocumentFormat.OpenXml.Packaging;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Application.Labs.Rubric;
using EducationAssistant.Domain.Labs;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.InternalApi.AI;

public sealed class OpenAiLabRubricCompiler : ILabRubricCompiler
{
    private readonly IChatClient _chatClient;
    private readonly ILabEvaluationProfileRepository _profileRepo;
    private readonly ILaboratoryWorkRepository _labRepo;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<OpenAiLabRubricCompiler> _logger;

    private const string MediaTypePdf = "application/pdf";
    private const string MediaTypeDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    // ~10 000 chars ≈ 2500 tokens — keeps compile call affordable
    private const int MaxAssignmentFileChars = 10_000;

    private const string CompileSystemPrompt = """
        Ты составляешь компактную рубрику проверки студенческой лабораторной работы для системы автоматической AI-проверки.
        На входе — метаданные и текст условия лабораторной работы (название, описание, дополнительные требования преподавателя, текст задания).
        На выходе — компактная JSON рубрика для использования AI-рецензентом при каждой проверке студенческих работ.

        СТРОГИЕ ЗАПРЕТЫ:
        - Нельзя добавлять score, points, weight, percent, max_points, scoring_policy — рубрика не предназначена для числовой оценки.
        - Если преподаватель явно написал баллы — сохрани как teacher_grading_note, не используй автоматически.
        - Нельзя добавлять любые поля, требующие числовой оценки от AI.

        Целевой объём: 1500–2500 токенов. Будь конкретным и лаконичным. Не дублируй очевидное.

        Выдай ответ строго JSON по схеме ниже. Никакого текста вне JSON.

        {
          "lab_identity": {
            "number": 0,
            "title": "string",
            "topic": "string (краткая тема)"
          },
          "criteria": [
            {
              "criterion_id": "REQ-1",
              "component": "code|report|both",
              "title": "string",
              "description": "string (конкретное требование)",
              "required": true,
              "severity_if_missing": "low|medium|high",
              "evidence_expectation": "string (что должен найти рецензент в качестве доказательства)"
            }
          ],
          "forbidden_or_wrong_patterns": [
            {
              "pattern_id": "BAD-1",
              "component": "code|report|both",
              "title": "string",
              "severity": "low|medium|high",
              "description": "string (что недопустимо и почему)"
            }
          ],
          "testing_requirements": ["string (требования к тестированию)"],
          "report_requirements": ["string (обязательные разделы и требования к отчёту)"],
          "variant_rules": "string|null (правила вариантов, если применимо)",
          "critical_fail_conditions": ["string (условие полного провала — оформляется как high-severity issue)"],
          "teacher_grading_note": "string|null (примечание если преподаватель указал баллы — только для справки)"
        }
        """;

    public OpenAiLabRubricCompiler(
        IChatClient chatClient,
        ILabEvaluationProfileRepository profileRepo,
        ILaboratoryWorkRepository labRepo,
        IUnitOfWork uow,
        ILogger<OpenAiLabRubricCompiler> logger)
    {
        _chatClient = chatClient;
        _profileRepo = profileRepo;
        _labRepo = labRepo;
        _uow = uow;
        _logger = logger;
    }

    public async Task CompileAsync(int labId, CancellationToken ct = default)
    {
        var profile = await _profileRepo.GetByLabIdAsync(labId, ct);
        if (profile is null)
        {
            _logger.LogWarning("Compile rubric: evaluation profile for lab {LabId} not found, skipping", labId);
            return;
        }

        // Idempotency: skip if already compiled with current fingerprint
        if (profile.CompileStatus == RubricCompileStatus.Ready)
        {
            _logger.LogInformation("Compile rubric: lab {LabId} already has ready rubric, skipping", labId);
            return;
        }

        var lab = await _labRepo.GetByIdWithAssignmentFileAsync(labId, ct);
        if (lab is null)
        {
            profile.MarkFailed("lab_not_found");
            await _uow.SaveChangesAsync(ct);
            return;
        }

        _logger.LogInformation("Compile rubric: starting for lab {LabId} (#{Number})", labId, lab.Number);

        try
        {
            var userMessage = BuildUserMessage(lab, profile.TeacherPrompt);
            List<ChatMessage> messages =
            [
                new ChatMessage(ChatRole.System, CompileSystemPrompt),
                new ChatMessage(ChatRole.User, userMessage),
            ];

            var options = new ChatOptions { ResponseFormat = ChatResponseFormat.Json };
            var response = await _chatClient.GetResponseAsync(messages, options, cancellationToken: ct);
            var rubricJson = response.Text;

            var contentHash = LabRubricDocument.ComputeContentHash(rubricJson);
            profile.MarkReady(rubricJson, contentHash);
            _logger.LogInformation("Compile rubric: lab {LabId} rubric compiled (v{Version})", labId, profile.RubricVersion);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Compile rubric: failed for lab {LabId}", labId);
            profile.MarkFailed(ex.Message);
        }

        await _uow.SaveChangesAsync(ct);
    }

    private static string BuildUserMessage(Domain.Labs.LaboratoryWork lab, string? teacherPrompt)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Лабораторная работа №{lab.Number}: {lab.Title}");

        if (!string.IsNullOrWhiteSpace(lab.Description))
        {
            sb.AppendLine();
            sb.AppendLine("=== ОПИСАНИЕ (HTML) ===");
            // Strip basic HTML tags for readability
            sb.AppendLine(StripHtml(lab.Description));
        }

        if (!string.IsNullOrWhiteSpace(teacherPrompt))
        {
            sb.AppendLine();
            sb.AppendLine("=== ДОПОЛНИТЕЛЬНЫЕ ТРЕБОВАНИЯ ПРЕПОДАВАТЕЛЯ ===");
            sb.AppendLine(teacherPrompt);
        }

        if (lab.AssignmentFile is not null)
        {
            var fileText = ExtractFileText(lab.AssignmentFile.Content, lab.AssignmentFile.ContentType);
            if (!string.IsNullOrWhiteSpace(fileText))
            {
                var truncated = fileText.Length > MaxAssignmentFileChars
                    ? fileText[..MaxAssignmentFileChars] + "\n…[файл обрезан]"
                    : fileText;
                sb.AppendLine();
                sb.AppendLine("=== ТЕКСТ ЗАДАНИЯ ===");
                sb.AppendLine(truncated);
            }
        }

        return sb.ToString();
    }

    private static string ExtractFileText(byte[] bytes, string contentType) =>
        contentType switch
        {
            MediaTypeDocx => ExtractDocxText(bytes),
            MediaTypePdf => string.Empty, // PDFs are binary; rubric is compiled from description+prompt
            _ => System.Text.Encoding.UTF8.GetString(bytes)
        };

    private static string ExtractDocxText(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var doc = WordprocessingDocument.Open(stream, isEditable: false);
        return doc.MainDocumentPart?.Document?.Body?.InnerText ?? string.Empty;
    }

    private static string StripHtml(string html)
    {
        // Basic tag removal — good enough for description preview
        return System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ")
            .Replace("&nbsp;", " ")
            .Replace("&lt;", "<")
            .Replace("&gt;", ">")
            .Replace("&amp;", "&")
            .Trim();
    }
}
