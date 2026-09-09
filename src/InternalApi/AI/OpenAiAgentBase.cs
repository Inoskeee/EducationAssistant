using System.Text.Json;
using EducationAssistant.Application.Labs.Pipeline;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.InternalApi.AI;

internal static class OpenAiAgentBase
{
    public static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = SnakeCaseLower.Instance,
        PropertyNameCaseInsensitive = true,
    };

    private sealed class SnakeCaseLower : JsonNamingPolicy
    {
        public static readonly SnakeCaseLower Instance = new();
        public override string ConvertName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            var sb = new System.Text.StringBuilder(name.Length + 4);
            for (var i = 0; i < name.Length; i++)
            {
                var c = name[i];
                if (char.IsUpper(c))
                {
                    if (i > 0 && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
                        sb.Append('_');
                    sb.Append(char.ToLowerInvariant(c));
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Calls the chat client requesting JSON, then deserializes into <typeparamref name="TOutput"/>.
    /// On parse failure, retries up to <see cref="LabAnalysisPipelineOptions.StageRetryAttempts"/> times
    /// with a short repair instruction.
    /// </summary>
    public static async Task<TOutput> CallJsonAsync<TOutput>(
        IChatClient chat,
        string systemPrompt,
        IReadOnlyList<AIContent> userContent,
        LabAnalysisPipelineOptions options,
        string stageName,
        ILogger logger,
        CancellationToken ct)
        where TOutput : class
    {
        var attempts = Math.Max(1, 1 + options.StageRetryAttempts);
        Exception? lastError = null;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                var messages = new List<ChatMessage>
                {
                    new(ChatRole.System, systemPrompt),
                    new(ChatRole.User, userContent.ToList()),
                };
                if (attempt > 1)
                {
                    messages.Add(new ChatMessage(ChatRole.System,
                        "Предыдущий ответ был невалидным JSON. Верни ТОЛЬКО валидный JSON по схеме без обёрток и комментариев."));
                }

                var chatOptions = new ChatOptions { ResponseFormat = ChatResponseFormat.Json };
                var response = await chat.GetResponseAsync(messages, chatOptions, ct);
                var text = response.Text ?? string.Empty;

                logger.LogInformation(
                    "Stage {Stage}: attempt={Attempt} response_chars={Chars}",
                    stageName, attempt, text.Length);

                var stripped = StripJsonFences(text);
                var parsed = JsonSerializer.Deserialize<TOutput>(stripped, JsonOpts);
                if (parsed is null)
                    throw new InvalidOperationException($"Stage {stageName} returned null payload.");
                return parsed;
            }
            catch (JsonException ex)
            {
                lastError = ex;
                logger.LogWarning(ex,
                    "Stage {Stage}: invalid JSON (attempt {Attempt}/{Max})",
                    stageName, attempt, attempts);
            }
        }

        throw new LabAnalysisStageFailedException(
            stageName,
            $"Stage {stageName}: model returned invalid JSON after {attempts} attempts.",
            lastError);
    }

    public static string StripJsonFences(string s)
    {
        if (string.IsNullOrEmpty(s)) return "{}";
        var t = s.Trim();
        if (t.StartsWith("```"))
        {
            var firstNewline = t.IndexOf('\n');
            if (firstNewline > 0) t = t[(firstNewline + 1)..];
            if (t.EndsWith("```")) t = t[..^3];
            t = t.Trim();
        }
        // Find the first { or [ to be safe.
        var firstBrace = t.IndexOfAny(['{', '[']);
        if (firstBrace > 0) t = t[firstBrace..];
        return t;
    }
}

