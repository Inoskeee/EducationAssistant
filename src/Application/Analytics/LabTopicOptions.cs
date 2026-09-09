namespace EducationAssistant.Application.Analytics;

public sealed class LabTopicOptions
{
    public const string Section = "LabTopics";

    /// <summary>Lab number (string key, e.g. "1") → list of topic keys covered by that lab.</summary>
    public Dictionary<string, List<string>> Map { get; set; } = new();

    /// <summary>
    /// Returns allowed topics for a student/group.
    /// Falls back to all observed topics when the map is unconfigured or no entries match.
    /// </summary>
    public IReadOnlySet<string> GetAllowedTopics(
        IEnumerable<int> completedLabNumbers,
        IEnumerable<string> allObservedTopics)
    {
        if (Map.Count == 0)
            return new HashSet<string>(allObservedTopics, StringComparer.OrdinalIgnoreCase);

        var topics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var labNum in completedLabNumbers)
        {
            if (Map.TryGetValue(labNum.ToString(), out var labTopics))
                foreach (var t in labTopics)
                    topics.Add(t);
        }

        return topics.Count > 0
            ? topics
            : new HashSet<string>(allObservedTopics, StringComparer.OrdinalIgnoreCase);
    }
}
