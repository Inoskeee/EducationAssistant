using EducationAssistant.Application.Labs.Pipeline;
using Xunit;

namespace EducationAssistant.Application.Tests.Labs.Pipeline;

public sealed class DeterministicAggregatorTests
{
    private static readonly LabAnalysisPipelineOptions Options = new();

    private static IssueDto Issue(
        string domain, string severity, string category, string topic, string title,
        string? file = null, string? func = null, int? lineStart = null, string? quote = null)
    {
        var ev = (file is null && func is null && lineStart is null)
            ? Array.Empty<EvidenceDto>()
            : new[] { new EvidenceDto(file, func, lineStart, lineStart, null, null, quote) };
        return new IssueDto(null, domain, severity, category, topic, title, "explanation", ev, "fix it");
    }

    [Fact]
    public void Aggregate_AssignsStableIssueIds()
    {
        var review = new ReviewAgentOutput(
            Array.Empty<CriterionResultDto>(),
            new[]
            {
                Issue("code", "high", "logic", "off_by_one", "Off-by-one A", "a.cs", "f", 10),
                Issue("code", "low", "naming", "naming_pascal", "Bad name", "b.cs", null, 1),
            },
            null, null, null, null);

        var aggregated = DeterministicAggregator.Aggregate(review, null, Options);

        Assert.All(aggregated.Issues, i => Assert.False(string.IsNullOrEmpty(i.IssueId)));
        Assert.Contains(aggregated.Issues, i => i.IssueId!.StartsWith("CODE-logic-off_by_one"));
        Assert.Contains(aggregated.Issues, i => i.IssueId!.StartsWith("CODE-naming-naming_pascal"));
    }

    [Fact]
    public void Aggregate_DedupesIdenticalIssues()
    {
        var review = new ReviewAgentOutput(
            Array.Empty<CriterionResultDto>(),
            new[]
            {
                Issue("code", "medium", "logic", "off_by_one", "Off-by-one in InsertAt", "a.cs", "InsertAt", 5),
                Issue("code", "medium", "logic", "off_by_one", "Off-by-one in InsertAt", "a.cs", "InsertAt", 5),
            },
            null, null, null, null);

        var aggregated = DeterministicAggregator.Aggregate(review, null, Options);

        Assert.Single(aggregated.Issues);
    }

    [Fact]
    public void Aggregate_KeepsHigherSeverityOnDedupe()
    {
        var review = new ReviewAgentOutput(
            Array.Empty<CriterionResultDto>(),
            new[]
            {
                Issue("code", "low", "logic", "off_by_one", "Off-by-one", "a.cs", "f", 10),
                Issue("code", "high", "logic", "off_by_one", "Off-by-one", "a.cs", "f", 10),
            },
            null, null, null, null);

        var aggregated = DeterministicAggregator.Aggregate(review, null, Options);

        Assert.Single(aggregated.Issues);
        Assert.Equal("high", aggregated.Issues[0].Severity);
    }

    [Fact]
    public void Aggregate_SortsBySeverityDescending()
    {
        var review = new ReviewAgentOutput(
            Array.Empty<CriterionResultDto>(),
            new[]
            {
                Issue("code", "low",    "naming",  "n",      "low one",    "a.cs"),
                Issue("code", "high",   "logic",   "topic1", "high one",   "b.cs"),
                Issue("code", "medium", "logic",   "topic2", "medium one", "c.cs"),
            },
            null, null, null, null);

        var aggregated = DeterministicAggregator.Aggregate(review, null, Options);

        Assert.Equal("high",   aggregated.Issues[0].Severity);
        Assert.Equal("medium", aggregated.Issues[1].Severity);
        Assert.Equal("low",    aggregated.Issues[2].Severity);
    }

    [Fact]
    public void Aggregate_CountsMetricsFromIssuesAndCriteria()
    {
        var review = new ReviewAgentOutput(
            new[]
            {
                new CriterionResultDto("REQ-1", "t", "code", "met", true, Array.Empty<EvidenceDto>(), Array.Empty<string>(), null),
                new CriterionResultDto("REQ-2", "t", "code", "missing", true, Array.Empty<EvidenceDto>(), Array.Empty<string>(), null),
                new CriterionResultDto("REQ-3", "t", "code", "partial", false, Array.Empty<EvidenceDto>(), Array.Empty<string>(), null),
            },
            new[]
            {
                Issue("code", "high",   "logic", "topic_a", "A"),
                Issue("code", "medium", "logic", "topic_b", "B"),
                Issue("code", "low",    "style", "topic_c", "C"),
            },
            null, null, null, null);

        var aggregated = DeterministicAggregator.Aggregate(review, null, Options);

        Assert.Equal(3, aggregated.Metrics.IssuesTotal);
        Assert.Equal(1, aggregated.Metrics.IssuesHigh);
        Assert.Equal(1, aggregated.Metrics.IssuesMedium);
        Assert.Equal(1, aggregated.Metrics.IssuesLow);
        Assert.Equal(1, aggregated.Metrics.CriteriaMet);
        Assert.Equal(1, aggregated.Metrics.CriteriaMissing);
        Assert.Equal(1, aggregated.Metrics.CriteriaPartial);
        Assert.Equal("critical", aggregated.Metrics.ReviewStatus);
    }

    [Fact]
    public void Aggregate_NoIssuesNoMissing_ReturnsOk()
    {
        var review = new ReviewAgentOutput(
            new[] { new CriterionResultDto("REQ-1", "t", "code", "met", false, Array.Empty<EvidenceDto>(), Array.Empty<string>(), null) },
            Array.Empty<IssueDto>(),
            null, null, null, null);

        var aggregated = DeterministicAggregator.Aggregate(review, null, Options);

        Assert.Equal("ok", aggregated.Metrics.ReviewStatus);
    }

    [Fact]
    public void Aggregate_LimitsCompactIssuesByOption()
    {
        var opts = new LabAnalysisPipelineOptions { MaxIssuesForRecommendations = 2 };
        var review = new ReviewAgentOutput(
            Array.Empty<CriterionResultDto>(),
            new[]
            {
                Issue("code", "high",   "logic", "t1", "A"),
                Issue("code", "high",   "logic", "t2", "B"),
                Issue("code", "medium", "logic", "t3", "C"),
                Issue("code", "low",    "style", "t4", "D"),
            },
            null, null, null, null);

        var aggregated = DeterministicAggregator.Aggregate(review, null, opts);

        Assert.Equal(2, aggregated.CompactIssues.Count);
    }
}
