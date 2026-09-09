using System.Text;
using EducationAssistant.Application.Labs;
using EducationAssistant.Application.Labs.Pipeline;
using EducationAssistant.Application.Labs.Rubric;

namespace EducationAssistant.InternalApi.AI;

internal static class AgentContextBuilder
{
    /// <summary>
    /// Builds the shared "lab context" block that prefaces each agent's user message.
    /// <paramref name="componentFilter"/> ("code" / "report" / null) projects the rubric
    /// down to the entries relevant to the calling reviewer so that, e.g., a Code Reviewer
    /// never sees report-only criteria. Pass <c>null</c> for combined/legacy submissions
    /// or for agents that work on the artifact rather than the rubric (e.g. Suspicion).
    /// </summary>
    public static string BuildContext(LabRuntimeContext ctx, string? componentFilter = null)
    {
        var sb = new StringBuilder();

        sb.Append("=== ЛАБОРАТОРНАЯ РАБОТА №").Append(ctx.LabNumber).Append(": ").AppendLine(ctx.LabTitle);
        sb.AppendLine();

        var rubricJson = LabRubricRuntimeFilter.FilterByComponent(ctx.CompiledRubricJson, componentFilter);
        if (!string.IsNullOrEmpty(rubricJson))
        {
            sb.AppendLine("=== РУБРИКА (JSON) ===");
            sb.AppendLine(Truncate(rubricJson!, LabAnalysisLimits.MaxRubricRuntimeChars));
            sb.AppendLine();
        }

        if (!string.IsNullOrEmpty(ctx.TeacherPrompt))
        {
            sb.AppendLine("=== ДОПОЛНИТЕЛЬНЫЕ ИНСТРУКЦИИ ПРЕПОДАВАТЕЛЯ ===");
            sb.AppendLine(Truncate(ctx.TeacherPrompt!, LabAnalysisLimits.MaxTeacherPromptChars));
            sb.AppendLine();
        }

        if (string.IsNullOrEmpty(ctx.CompiledRubricJson) && !string.IsNullOrEmpty(ctx.DescriptionFallback))
        {
            sb.AppendLine("=== УСЛОВИЕ ЛАБОРАТОРНОЙ ===");
            sb.AppendLine(Truncate(ctx.DescriptionFallback!, LabAnalysisLimits.MaxFallbackDescriptionChars));
            sb.AppendLine();
        }

        var result = sb.ToString().TrimEnd();
        return result.Length > LabAnalysisLimits.MaxRuntimeContextChars
            ? result[..LabAnalysisLimits.MaxRuntimeContextChars]
            : result;
    }

    private static string Truncate(string s, int max)
        => s.Length <= max ? s : s[..max] + "…[обрезано]";
}
