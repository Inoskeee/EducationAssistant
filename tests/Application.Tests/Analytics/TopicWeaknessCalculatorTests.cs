using System.Reflection;
using EducationAssistant.Application.Analytics;
using EducationAssistant.Domain.Labs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EducationAssistant.Application.Tests.Analytics;

public sealed class TopicWeaknessCalculatorTests
{
    private static readonly TopicWeaknessWeightsOptions DefaultWeights = new();
    private static readonly NullLogger<object> Logger = NullLogger<object>.Instance;

    private static string IssuesJson(params (string category, string severity)[] items)
    {
        var entries = string.Join(",", items.Select(x =>
            $@"{{""category"":""{x.category}"",""severity"":""{x.severity}""}}"));
        return $@"{{""analytics"":{{""issue_items"":[{entries}]}}}}";
    }

    // ── ParseTopicIssues ──────────────────────────────────────────────────────

    [Fact]
    public void ParseTopicIssues_ExtractsSeverityCorrectly()
    {
        var json = IssuesJson(("naming", "high"), ("naming", "medium"), ("structure", "low"));

        var result = TopicWeaknessCalculator.ParseTopicIssues(json, submissionId: 1, Logger);

        Assert.Equal(2, result.Count);
        var naming = result.First(r => r.TopicKey == "naming");
        Assert.Equal(1, naming.High);
        Assert.Equal(1, naming.Medium);
        Assert.Equal(0, naming.Low);

        var structure = result.First(r => r.TopicKey == "structure");
        Assert.Equal(0, structure.High);
        Assert.Equal(0, structure.Medium);
        Assert.Equal(1, structure.Low);
    }

    [Fact]
    public void ParseTopicIssues_AbsentSeverityFallsBackToLow()
    {
        var json = @"{""analytics"":{""issue_items"":[{""category"":""logic""}]}}";

        var result = TopicWeaknessCalculator.ParseTopicIssues(json, 1, Logger);

        var logic = result.Single();
        Assert.Equal("logic", logic.TopicKey);
        Assert.Equal(0, logic.High);
        Assert.Equal(0, logic.Medium);
        Assert.Equal(1, logic.Low);
    }

    [Fact]
    public void ParseTopicIssues_StudentViewAnalyticsFallback()
    {
        var json = @"{""student_view"":{""analytics"":{""issue_items"":[{""category"":""exceptions"",""severity"":""high""}]}}}";

        var result = TopicWeaknessCalculator.ParseTopicIssues(json, 1, Logger);

        Assert.Single(result);
        Assert.Equal("exceptions", result[0].TopicKey);
        Assert.Equal(1, result[0].High);
    }

    [Fact]
    public void ParseTopicIssues_MalformedJsonReturnsEmpty()
    {
        var result = TopicWeaknessCalculator.ParseTopicIssues("not json", 1, Logger);
        Assert.Empty(result);
    }

    [Fact]
    public void ParseTopicIssues_NoIssueItemsReturnsEmpty()
    {
        var result = TopicWeaknessCalculator.ParseTopicIssues(@"{""analytics"":{}}", 1, Logger);
        Assert.Empty(result);
    }

    // ── CalculateWeakTopics ───────────────────────────────────────────────────

    [Fact]
    public void CalculateWeakTopics_EmptySubmissionsReturnsEmpty()
    {
        var result = TopicWeaknessCalculator.CalculateWeakTopics(
            Array.Empty<LabSubmission>(), new HashSet<string>(), DefaultWeights, Logger);

        Assert.Empty(result);
    }

    [Fact]
    public void CalculateWeakTopics_FilteredByAllowedTopics()
    {
        var submissions = new[] { MakeSubmission(1, 1, IssuesJson(("naming", "high"), ("logic", "high"))) };
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "naming" };

        var result = TopicWeaknessCalculator.CalculateWeakTopics(submissions, allowed, DefaultWeights, Logger);

        Assert.Single(result);
        Assert.Equal("naming", result[0].TopicKey);
    }

    [Fact]
    public void CalculateWeakTopics_EmptyAllowedTopicsAllowsAll()
    {
        var submissions = new[] { MakeSubmission(1, 1, IssuesJson(("naming", "high"), ("logic", "medium"))) };

        var result = TopicWeaknessCalculator.CalculateWeakTopics(
            submissions, new HashSet<string>(), DefaultWeights, Logger);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void CalculateWeakTopics_HighSeverityRanksHigher()
    {
        var submissions = new[] { MakeSubmission(1, 1, IssuesJson(("low_topic", "low"), ("high_topic", "high"))) };

        var result = TopicWeaknessCalculator.CalculateWeakTopics(
            submissions, new HashSet<string>(), DefaultWeights, Logger);

        Assert.Equal("high_topic", result[0].TopicKey);
    }

    [Fact]
    public void CalculateWeakTopics_RecurrenceAcrossMultipleLabs()
    {
        var submissions = new[]
        {
            MakeSubmission(1, 1, IssuesJson(("naming", "low"))),
            MakeSubmission(2, 2, IssuesJson(("naming", "low"))),
            MakeSubmission(3, 3, IssuesJson(("other", "medium"))),
        };

        var result = TopicWeaknessCalculator.CalculateWeakTopics(
            submissions, new HashSet<string>(), DefaultWeights, Logger);

        var naming = result.FirstOrDefault(r => r.TopicKey == "naming");
        Assert.NotNull(naming);
        Assert.Equal(2, naming.Recurrence);
        Assert.Equal(new[] { 1, 2 }, naming.AffectedLabNumbers.ToArray());
    }

    [Fact]
    public void CalculateWeakTopics_ReturnsAtMostFive()
    {
        var items = Enumerable.Range(1, 8)
            .Select(i => ($"topic{i}", "medium"))
            .ToArray();

        var submissions = new[] { MakeSubmission(1, 1, IssuesJson(items)) };

        var result = TopicWeaknessCalculator.CalculateWeakTopics(
            submissions, new HashSet<string>(), DefaultWeights, Logger);

        Assert.True(result.Count <= 5);
    }

    [Fact]
    public void CalculateWeakTopics_PersistentTrendLabelWhenTopicInRecentLabs()
    {
        var submissions = new[]
        {
            MakeSubmission(1, 1, IssuesJson(("naming", "high"))),
            MakeSubmission(2, 2, IssuesJson(("naming", "high"))),
        };

        var result = TopicWeaknessCalculator.CalculateWeakTopics(
            submissions, new HashSet<string>(), DefaultWeights, Logger);

        var naming = result.First(r => r.TopicKey == "naming");
        Assert.Equal("persistent", naming.TrendLabel);
    }

    [Fact]
    public void CalculateWeakTopics_ImprovingTrendLabelWhenTopicNotInRecentLabs()
    {
        // naming only in lab 1; lab 2 is the recent one with no naming issue
        var submissions = new[]
        {
            MakeSubmission(1, 1, IssuesJson(("naming", "high"))),
            MakeSubmission(2, 2, IssuesJson(("other", "low"))),
        };

        var result = TopicWeaknessCalculator.CalculateWeakTopics(
            submissions, new HashSet<string>(), DefaultWeights, Logger);

        var naming = result.FirstOrDefault(r => r.TopicKey == "naming");
        Assert.NotNull(naming);
        Assert.Equal("improving", naming.TrendLabel);
    }

    [Fact]
    public void CalculateWeakTopics_ExplainabilityIsNonEmpty()
    {
        var submissions = new[] { MakeSubmission(1, 1, IssuesJson(("naming", "high"))) };

        var result = TopicWeaknessCalculator.CalculateWeakTopics(
            submissions, new HashSet<string>(), DefaultWeights, Logger);

        var naming = result.First();
        Assert.False(string.IsNullOrWhiteSpace(naming.Explainability));
        Assert.Contains("ЛР", naming.Explainability);
    }

    // ── BuildRecommendations ──────────────────────────────────────────────────

    [Fact]
    public void BuildRecommendations_ReturnsAtMostThreeByDefault()
    {
        var weakTopics = Enumerable.Range(1, 5)
            .Select(i => new TopicWeaknessDto(
                $"topic{i}", $"Topic {i}", 0.9 - i * 0.1,
                HighCount: 1, MediumCount: 0, LowCount: 0,
                Recurrence: 1, AffectedLabNumbers: new[] { 1 },
                TrendLabel: "persistent", Explainability: "reason"))
            .ToList();

        var recs = TopicWeaknessCalculator.BuildRecommendations(weakTopics);

        Assert.Equal(3, recs.Count);
    }

    [Fact]
    public void BuildRecommendations_EachHasActionsAndSuccessCriteria()
    {
        var weakTopic = new TopicWeaknessDto(
            "naming", "Naming", 0.8,
            HighCount: 2, MediumCount: 0, LowCount: 0,
            Recurrence: 2, AffectedLabNumbers: new[] { 1, 2 },
            TrendLabel: "persistent", Explainability: "reason");

        var recs = TopicWeaknessCalculator.BuildRecommendations(new[] { weakTopic });

        Assert.Single(recs);
        Assert.NotEmpty(recs[0].Actions);
        Assert.False(string.IsNullOrWhiteSpace(recs[0].SuccessCriteria));
    }

    // ── LabTopicOptions ───────────────────────────────────────────────────────

    [Fact]
    public void LabTopicOptions_EmptyMapAllowsAllObservedTopics()
    {
        var options = new LabTopicOptions();
        var observed = new[] { "naming", "logic", "structure" };
        var allowed = options.GetAllowedTopics(new[] { 1, 2 }, observed);
        Assert.Equal(3, allowed.Count);
    }

    [Fact]
    public void LabTopicOptions_RestrictsToMapEntries()
    {
        var options = new LabTopicOptions
        {
            Map = new Dictionary<string, List<string>>
            {
                ["1"] = new() { "naming", "logic" },
                ["2"] = new() { "structure" }
            }
        };
        var observed = new[] { "naming", "logic", "structure", "advanced_topic" };

        var allowed = options.GetAllowedTopics(new[] { 1 }, observed);

        Assert.Contains("naming", allowed);
        Assert.Contains("logic", allowed);
        Assert.DoesNotContain("structure", allowed);
        Assert.DoesNotContain("advanced_topic", allowed);
    }

    [Fact]
    public void LabTopicOptions_FallsBackToObservedWhenLabsNotInMap()
    {
        var options = new LabTopicOptions
        {
            Map = new Dictionary<string, List<string>> { ["5"] = new() { "advanced" } }
        };
        var observed = new[] { "naming", "logic" };

        var allowed = options.GetAllowedTopics(new[] { 1 }, observed);

        Assert.Equal(2, allowed.Count);
        Assert.Contains("naming", allowed);
    }

    [Fact]
    public void LabTopicOptions_UnionOfMultipleCompletedLabs()
    {
        var options = new LabTopicOptions
        {
            Map = new Dictionary<string, List<string>>
            {
                ["1"] = new() { "variables", "io" },
                ["2"] = new() { "loops", "functions" }
            }
        };

        var allowed = options.GetAllowedTopics(new[] { 1, 2 }, Enumerable.Empty<string>());

        Assert.Equal(4, allowed.Count);
    }

    // ── PrettifyTopicKey ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("naming_conventions", "Naming Conventions")]
    [InlineData("error-handling", "Error Handling")]
    [InlineData("logic", "Logic")]
    [InlineData("", "")]
    public void PrettifyTopicKey_ConvertsCorrectly(string input, string expected)
    {
        Assert.Equal(expected, TopicWeaknessCalculator.PrettifyTopicKey(input));
    }

    // ── CalculateGroupWeakTopics ──────────────────────────────────────────────

    [Fact]
    public void CalculateGroupWeakTopics_EmptySubmissionsReturnsEmpty()
    {
        var result = TopicWeaknessCalculator.CalculateGroupWeakTopics(
            Array.Empty<LabSubmission>(), 5, new HashSet<string>(), DefaultWeights, Logger);
        Assert.Empty(result);
    }

    [Fact]
    public void CalculateGroupWeakTopics_ShareOfStudentsIsCorrect()
    {
        var submissions = new[]
        {
            MakeSubmission(1, 1, IssuesJson(("naming", "high"), ("logic", "low")), studentId: 10),
            MakeSubmission(2, 2, IssuesJson(("naming", "medium")),                  studentId: 20),
        };

        var result = TopicWeaknessCalculator.CalculateGroupWeakTopics(
            submissions, totalActiveStudents: 2, new HashSet<string>(), DefaultWeights, Logger);

        var naming = result.FirstOrDefault(r => r.TopicKey == "naming");
        Assert.NotNull(naming);
        Assert.Equal(1.0, naming.ShareOfStudentsAffected);

        var logic = result.FirstOrDefault(r => r.TopicKey == "logic");
        Assert.NotNull(logic);
        Assert.Equal(0.5, logic.ShareOfStudentsAffected);
    }

    [Fact]
    public void CalculateGroupWeakTopics_FilteredByAllowedTopics()
    {
        var submissions = new[]
        {
            MakeSubmission(1, 1, IssuesJson(("naming", "high"), ("secret", "high")), studentId: 10)
        };
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "naming" };

        var result = TopicWeaknessCalculator.CalculateGroupWeakTopics(
            submissions, 1, allowed, DefaultWeights, Logger);

        Assert.All(result, r => Assert.Equal("naming", r.TopicKey));
    }

    [Fact]
    public void BuildReteachRecommendations_PriorityHighWhenWidespreadAndSevere()
    {
        var groupTopic = new GroupTopicWeaknessDto(
            "naming", "Naming", 0.9,
            ShareOfStudentsAffected: 0.7,
            AverageSeverityScore: 5.0,
            TrendLabel: "persistent",
            AffectedStudentIds: new[] { 1, 2, 3 },
            Explainability: "widespread");

        var recs = TopicWeaknessCalculator.BuildReteachRecommendations(new[] { groupTopic });

        Assert.Single(recs);
        Assert.Equal("high", recs[0].Priority);
        Assert.False(string.IsNullOrWhiteSpace(recs[0].Why));
    }

    [Fact]
    public void BuildReteachRecommendations_PriorityLowWhenNarrowAndMild()
    {
        var groupTopic = new GroupTopicWeaknessDto(
            "minor", "Minor", 0.1,
            ShareOfStudentsAffected: 0.1,
            AverageSeverityScore: 1.0,
            TrendLabel: "improving",
            AffectedStudentIds: new[] { 1 },
            Explainability: "minor");

        var recs = TopicWeaknessCalculator.BuildReteachRecommendations(new[] { groupTopic });

        Assert.Single(recs);
        Assert.Equal("low", recs[0].Priority);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static LabSubmission MakeSubmission(
        int submissionId, int labNumber, string resultJson, int studentId = 1)
    {
        var labWork = LaboratoryWork.Create(
            number: labNumber,
            title: $"ЛР {labNumber}",
            description: null,
            deadlineUtc: null,
            defaultMaxAttempts: 3);

        var submission = LabSubmission.Create(
            studentUserId: studentId,
            laboratoryWorkId: 100 + labNumber,
            attemptNumber: 1,
            originalFileName: "file.docx",
            contentType: "application/docx",
            fileSizeBytes: 1000,
            component: LabComponentType.Report);

        submission.Complete(DateTimeOffset.UtcNow);

        var result = LabSubmissionResult.Create(
            labSubmissionId: submissionId,
            schemaVersion: "2.0",
            language: "C#",
            documentTitle: null,
            analyzedAtUtc: DateTimeOffset.UtcNow,
            resultJson: resultJson,
            issuesTotal: 3,
            issuesHigh: 1,
            issuesMedium: 1,
            issuesLow: 1,
            recommendationsTotal: 2,
            criteriaMet: null,
            criteriaPartial: null,
            criteriaMissing: null,
            criteriaUnknown: null,
            reviewStatus: "has_remarks");

        SetProp(submission, "LaboratoryWork", labWork);
        SetProp(submission, "Result", result);

        return submission;
    }

    private static void SetProp(object obj, string propertyName, object? value)
    {
        var prop = obj.GetType().GetProperty(propertyName,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException(
                $"Property {propertyName} not found on {obj.GetType().Name}");
        prop.SetValue(obj, value);
    }
}
