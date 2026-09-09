namespace EducationAssistant.Application.Analytics;

public static class AnalyticsHelper
{
    public static string StripMarkdownFences(string json)
    {
        var s = json.Trim();
        if (!s.StartsWith("```"))
            return s;
        var newline = s.IndexOf('\n');
        if (newline >= 0) s = s[(newline + 1)..];
        if (s.EndsWith("```")) s = s[..^3];
        return s.Trim();
    }
}
