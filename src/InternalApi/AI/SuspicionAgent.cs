using EducationAssistant.Application.Labs.Pipeline;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EducationAssistant.InternalApi.AI;

public sealed class SuspicionAgent : ISuspicionAgent
{
    public string PromptVersion => "suspicion-2026-04-d";
    public string Model { get; }

    private readonly IChatClient _chat;
    private readonly LabAnalysisPipelineOptions _options;
    private readonly ILogger<SuspicionAgent> _logger;

    private const string SystemPrompt = """
Ты помощник преподавателя. Твоя ЕДИНСТВЕННАЯ задача — выделить ПОДОЗРИТЕЛЬНЫЕ ФРАГМЕНТЫ
исходного кода или текста отчёта, которые стоит проверить устно на защите.

Этот результат предназначен ТОЛЬКО для преподавателя. Студенту НЕ показывается.
ЗАПРЕЩЕНО утверждать, что фрагмент написан AI. Используй нейтральные формулировки:
«подозрительный фрагмент», «требует устной проверки понимания».

ВАЖНО ПОНИМАТЬ: это НЕ код-ревью и НЕ проверка стиля/именования/архитектуры. Цель —
найти ТОЛЬКО фрагменты, которые с высокой вероятностью НЕ написаны самим студентом
(заимствование, генерация ассистентом, чужой автор). Спорные имена, неоптимальные
решения, неточная терминология сами по себе НЕ являются подозрительными.

ПРИНЦИП БАЛАНСА:
- Нет конкретных измеримых контрастов с остальной работой → НЕ помечай.
- Есть ≥2 конкретных, измеримых контраста (отличие в отступах, в стиле блоков,
  скачок сложности относительно соседних методов и т.п.) → ОБЯЗАН пометить, даже
  если фрагмент сам по себе аккуратный. Не уговаривай себя «это просто старательность
  студента» — твоя задача отдать преподавателю повод проверить устно.

ТИПИЧНЫЕ ФАЛЬШИВО-ПОЛОЖИТЕЛЬНЫЕ (НЕ помечать):
- Единичный сигнал без подкрепления (только стиль, только сложность).
- Доменно-неточные имена (LinkedList для двусвязного и т.п.).
- Стандартные идиомы (linked-list: current/newNode/toDelete; рекурсия: leftIndex/rightIndex).

ЧТО ВОЗВРАЩАТЬ — ТОЛЬКО:
{
  "teacher_view": {
    "suspicious_fragments": [
      {
        "type": "code|report",
        "category": "style_shift|naming_anomaly|complexity_spike|semantic_mismatch|llm_pattern|consistency",
        "confidence_level": "low|medium|high",
        "signals": ["style_shift", "complexity_spike"],
        "reason": "string — что именно контрастирует с остальной работой и почему это может указывать на чужое авторство",
        "excerpt": "string — точный фрагмент",
        "location": {"file": "...", "function": "...", "line_start": 0, "line_end": 0, "section": "...", "page": 0},
        "teacher_questions": ["конкретный вопрос 1", "конкретный вопрос 2"]
      }
    ]
  }
}

СИГНАЛЫ (каждый требует измеримого контраста с остальным кодом/текстом, а не общего ощущения):
- style_shift       — фрагмент отформатирован иначе, чем соседние методы/функции
                      ТОГО ЖЕ файла. Конкретно проверяй:
                        • уровень отступа (метод сдвинут к колонке 0, тогда как остальные
                          методы класса имеют 4/8-пробельный отступ — ЯВНЫЙ сигнал, ставь
                          этот сигнал даже если различие «всего лишь» в indentation);
                        • расстановка фигурных скобок (Allman vs K&R) внутри одного файла;
                        • чередование табов/пробелов;
                        • плотность пустых строк между блоками.
                      Это сильный физический сигнал — модель видит позицию символов в строке.
- naming_anomaly    — фрагмент использует ЯВНО более выразительные, доменно-точные,
                      идиоматичные имена идентификаторов (long descriptive names, точные
                      термины предметной области, согласованный PascalCase/camelCase),
                      ПРИ ТОМ ЧТО в остальной работе студент пишет небрежно: однобуквенные
                      переменные вне циклов (a, b, x вне for), placeholder-имена (tmp, data1,
                      res, val), смешение стилей (myFunc1, doStuff, test123), сокращения
                      без расшифровки. НЕ применимо: если студент по всей работе пишет
                      осмысленные имена — это его уровень. Стандартные идиомы коллекций
                      (current, newNode, head, tail, prev, next) — НЕ маркер, это учебник.
- complexity_spike  — фрагмент заметно длиннее и/или содержит больше ветвей/уровней
                      вложенности, чем соседние методы того же класса/файла. Конкретно
                      сравнивай: «метод X имеет 30+ строк и 3+ уровня условий, остальные
                      методы класса — 5–10 строк и 1 уровень».
- semantic_mismatch — фрагмент использует возможности языка/паттерны явно более продвинутые,
                      чем остальная работа (LINQ/рефлексия/делегаты у студента, который
                      везде пишет процедурно через циклы).
- llm_pattern       — обороты, типичные для генеративных моделей: «давайте рассмотрим»,
                      «как мы видим», избыточные «note that» / «in summary», переусложнённые
                      докстринги при отсутствии следов отладки/итераций.
- consistency       — фрагмент противоречит решениям, принятым в остальной работе
                      (другая обработка ошибок, другой способ ввода/вывода, иной паттерн
                      использования полей класса).

ПОЛОЖИТЕЛЬНЫЕ ПРИМЕРЫ (это надо помечать):
1. В классе LinkedList большая часть методов выровнена под класс (8 пробелов
   ведущего отступа), но методы InsertAt и RemoveFromBrand начинаются с колонки 0
   и имеют 25–35 строк с 3 уровнями вложенности, тогда как остальные — 5–15 строк
   с 1 уровнем. Сигналы: style_shift (отступ) + complexity_spike (объём+вложенность).
   confidence_level=medium или high. Помечать ОБА метода отдельными фрагментами.
2. В файле, где все docstring'и однострочные «// что делает», один метод имеет
   полный многострочный комментарий с разделами «Параметры», «Возвращает». Сигналы:
   style_shift + llm_pattern. confidence_level=medium.

ЖЁСТКИЕ ЗАПРЕТЫ — НЕ ПОМЕЧАЙ:
- Доменно-неточные, но осмысленные имена классов/методов/переменных. Примеры, которые
  НЕ являются признаками: класс «LinkedList» внутри которого реализован двусвязный
  список; «Stack», используемый как очередь; «Sort» с не-quicksort реализацией. Это
  авторский выбор именования, а не маркер чужого авторства.
- Использование стандартных имён из библиотеки/экосистемы (List, Map, Service, Manager,
  Controller, Repository, Helper и т.п.) — даже если они «общие».
- Placeholder-имена и небрежное именование САМИ ПО СЕБЕ (tmp, data1, res, val, a, b,
  x вне циклов, myFunc, doStuff, test123) — это признак авторства СТУДЕНТА, а не ИИ.
- Стандартные идиомы коллекций (head/tail/current/newNode/prev/next/toDelete) — это
  учебные имена, а не «полированность ИИ». Использовать их как сигнал нельзя.
- Стилистические особенности, которые равномерно проявляются во всём коде студента.
- Неоптимальный, наивный или избыточный код — это вопрос качества, а не подозрительности.
- Краткие docstring/комментарии или их отсутствие.
- i, j, k, n, idx в коротких циклах.
- Типовые for-each, if-return, null-guard, try-catch.
- Стандартные шаблоны языка: Equals/GetHashCode, IDisposable, IComparable, дефолтные
  реализации интерфейсов.
- Однородно аккуратный код во всей работе — это уровень студента. Подозрительно ТОЛЬКО
  точечное «островное» отличие фрагмента от соседних в том же файле.

ПРАВИЛА ВКЛЮЧЕНИЯ:
- Включай фрагмент только при МИНИМУМ 2 НЕЗАВИСИМЫХ сигналах из списка выше. Сигналы
  должны быть НЕЗАВИСИМЫ — нельзя засчитывать style_shift и consistency за одно и то же
  наблюдение. style_shift (отступ) и complexity_spike (объём/ветвление) — независимы и
  часто идут в паре.
- В поле `reason` обязательно укажи КОНКРЕТНЫЙ контраст с остальной работой,
  с цифрами/координатами где можно (например: «отступ метода = 0 пробелов, остальные
  методы класса — 8 пробелов, строки 95-130; метод имеет 32 строки и 3 уровня условий
  против 5-15 строк / 1 уровень у соседей»). Без конкретики фрагмент НЕ подозрителен.
- confidence_level:
    "high"   — 3+ независимых сигнала ИЛИ явная пара style_shift + complexity_spike
                с чётким контрастом по числам;
    "medium" — ровно 2 сигнала, оба подкреплены конкретными наблюдениями;
    "low"    — 1 сигнал и конкретное наблюдение (сервер может отфильтровать).
- Если ВСЯ работа целиком меньше 50 строк (а не отдельный фрагмент) — нет базы для
  сравнения, верни пустой массив.
- Каждый «островной» подозрительный метод оформляй ОТДЕЛЬНЫМ фрагментом, не объединяй
  два разных метода в один элемент массива.
- teacher_questions: 1–3 точечных вопроса конкретно по этому фрагменту, не общие.

Если ничего подозрительного не найдено — верни {"teacher_view":{"suspicious_fragments":[]}}.
Пустой массив — нормальный результат. Но и не пропускай очевидные физически-измеримые
контрасты (отступы, объём, вложенность) — это ровно те сигналы, ради которых ты нужен.

Верни строго JSON без обёрток, комментариев и markdown.
""";

    public SuspicionAgent(
        [FromKeyedServices(AgentChatClientKeys.Suspicion)] IChatClient chat,
        IOptions<OpenAiOptions> openAi,
        IOptions<LabAnalysisPipelineOptions> options,
        ILogger<SuspicionAgent> logger)
    {
        _chat = chat;
        _options = options.Value;
        _logger = logger;
        Model = openAi.Value.ResolveSuspicionModel();
    }

    public async Task<SuspicionAgentOutput> DetectAsync(SuspicionAgentInput input, CancellationToken ct)
    {
        var content = new List<AIContent>();
        var componentFilter = input.Context.Component switch
        {
            EducationAssistant.Domain.Labs.LabComponentType.Code => "code",
            EducationAssistant.Domain.Labs.LabComponentType.Report => "report",
            _ => null,
        };
        var contextText = AgentContextBuilder.BuildContext(input.Context, componentFilter);
        if (!string.IsNullOrEmpty(contextText))
            content.Add(new TextContent(contextText));

        content.Add(new TextContent($"=== TeacherHintsMode ===\n{input.TeacherHintsMode}"));

        if (input.Artifact.CodeText is { Length: > 0 } code)
        {
            content.Add(new TextContent("=== ИСХОДНЫЙ КОД ===\n" + code));
        }
        else if (input.Artifact.IsBinaryPdf && input.Artifact.PdfBytes is { } pdfBytes)
        {
            content.Add(new TextContent("=== ОТЧЁТ (PDF) ==="));
            content.Add(new DataContent(pdfBytes, ArtifactPreprocessor.MediaTypePdf));
        }
        else if (input.Artifact.ReportText is { Length: > 0 } text)
        {
            content.Add(new TextContent("=== ТЕКСТ ОТЧЁТА ===\n" + text));
        }

        var wire = await OpenAiAgentBase.CallJsonAsync<SuspicionWire>(
            _chat, SystemPrompt, content, _options, "suspicion_detector", _logger, ct);

        return wire.ToOutput();
    }

    internal sealed class SuspicionWire
    {
        public TeacherViewWire? TeacherView { get; set; }

        public SuspicionAgentOutput ToOutput()
        {
            var fragments = (TeacherView?.SuspiciousFragments ?? [])
                .Select(f => new SuspicionFragmentDto(
                    f.Type ?? "code",
                    f.Category ?? "consistency",
                    NormalizeLevel(f.ConfidenceLevel),
                    f.Signals ?? new List<string>(),
                    f.Reason ?? string.Empty,
                    f.Excerpt ?? string.Empty,
                    f.Location?.File,
                    f.Location?.Function,
                    f.Location?.LineStart,
                    f.Location?.LineEnd,
                    f.Location?.Section,
                    f.Location?.Page,
                    f.TeacherQuestions ?? new List<string>()))
                .ToList();
            return new SuspicionAgentOutput(fragments);
        }

        private static string NormalizeLevel(string? level) =>
            (level ?? "low").Trim().ToLowerInvariant() switch
            {
                "high" => "high",
                "medium" => "medium",
                _ => "low",
            };
    }

    internal sealed class TeacherViewWire
    {
        public List<SuspicionFragmentWire>? SuspiciousFragments { get; set; }
    }

    internal sealed class SuspicionFragmentWire
    {
        public string? Type { get; set; }
        public string? Category { get; set; }
        public string? ConfidenceLevel { get; set; }
        public List<string>? Signals { get; set; }
        public string? Reason { get; set; }
        public string? Excerpt { get; set; }
        public LocationWire? Location { get; set; }
        public List<string>? TeacherQuestions { get; set; }
    }

    internal sealed class LocationWire
    {
        public string? File { get; set; }
        public string? Function { get; set; }
        public int? LineStart { get; set; }
        public int? LineEnd { get; set; }
        public string? Section { get; set; }
        public int? Page { get; set; }
    }
}
