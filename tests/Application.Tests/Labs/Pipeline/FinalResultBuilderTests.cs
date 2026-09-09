using System.Text.Json;
using EducationAssistant.Application.Labs;
using EducationAssistant.Application.Labs.Pipeline;
using EducationAssistant.Domain.Labs;
using Xunit;

namespace EducationAssistant.Application.Tests.Labs.Pipeline;

public sealed class FinalResultBuilderTests
{
    private static readonly LabAnalysisPipelineOptions Options = new();

    private static readonly PipelineModels TestModels = new("test-model", "test-model", "test-model", "test-model");

    private static (LabRuntimeContext context, Artifact artifact) MakeBasics(LabComponentType component)
    {
        var ctx = new LabRuntimeContext(1, "Test Lab", component, null, null, null);
        var artifact = new Artifact(component, "application/zip", "abc", "abc",
            new[] { new ArtifactFileEntry("Program.cs", ".cs", 100, 10, false, null) },
            "0001: x", null, null, false);
        return (ctx, artifact);
    }

    [Fact]
    public void Build_ProducesSchemaVersion3()
    {
        var (ctx, artifact) = MakeBasics(LabComponentType.Code);
        var aggregated = new AggregatedReview(
            Array.Empty<CriterionResultDto>(), Array.Empty<IssueDto>(),
            null, null, null, null,
            new LabReviewDerivedMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, "ok"),
            Array.Empty<CompactReviewIssueFact>(), Array.Empty<CompactReviewCriterionFact>());

        var (json, _, _, _) = FinalResultBuilder.Build(ctx, artifact, aggregated, null, null,
            new[] { new PipelineStageReport("code_reviewer", "miss", "v") }, TestModels);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal("3.0", doc.RootElement.GetProperty("meta").GetProperty("schema_version").GetString());
    }

    [Fact]
    public void Build_ContainsNoScoresPointsPercent()
    {
        var (ctx, artifact) = MakeBasics(LabComponentType.Code);
        var aggregated = new AggregatedReview(
            Array.Empty<CriterionResultDto>(), Array.Empty<IssueDto>(),
            null, null, null, null,
            new LabReviewDerivedMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, "ok"),
            Array.Empty<CompactReviewIssueFact>(), Array.Empty<CompactReviewCriterionFact>());

        var (json, _, _, _) = FinalResultBuilder.Build(ctx, artifact, aggregated, null, null,
            Array.Empty<PipelineStageReport>(), TestModels);

        Assert.DoesNotContain("\"scores\"", json);
        Assert.DoesNotContain("\"points\"", json);
        Assert.DoesNotContain("\"percent\"", json);
        Assert.DoesNotContain("\"weight\"", json);
    }

    [Fact]
    public void Build_CodeOnly_OmitsReportFeedback()
    {
        var (ctx, artifact) = MakeBasics(LabComponentType.Code);
        var aggregated = new AggregatedReview(
            Array.Empty<CriterionResultDto>(), Array.Empty<IssueDto>(),
            null, null, null, null,
            new LabReviewDerivedMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, "ok"),
            Array.Empty<CompactReviewIssueFact>(), Array.Empty<CompactReviewCriterionFact>());

        var studentView = new StudentRecommendationOutput(
            "summary", new List<string>(), new List<PriorityActionDto>(),
            new StudentFeedbackBlockDto("c", new List<FeedbackRecommendationDto>()),
            null);

        var (json, _, _, _) = FinalResultBuilder.Build(ctx, artifact, aggregated, studentView, null,
            Array.Empty<PipelineStageReport>(), TestModels);

        using var doc = JsonDocument.Parse(json);
        var sv = doc.RootElement.GetProperty("student_view");
        Assert.True(sv.TryGetProperty("code_feedback", out _));
        Assert.False(sv.TryGetProperty("report_feedback", out _) && sv.GetProperty("report_feedback").ValueKind == JsonValueKind.Object);
    }

    [Fact]
    public void Build_RecommendationsTotal_ExcludesPriorityActions()
    {
        var (ctx, artifact) = MakeBasics(LabComponentType.Code);
        var aggregated = new AggregatedReview(
            Array.Empty<CriterionResultDto>(), Array.Empty<IssueDto>(),
            null, null, null, null,
            new LabReviewDerivedMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, "ok"),
            Array.Empty<CompactReviewIssueFact>(), Array.Empty<CompactReviewCriterionFact>());

        // 6 priority actions, 1 code recommendation, 0 report recommendations — badge should read "1"
        var actions = Enumerable.Range(1, 6)
            .Select(i => new PriorityActionDto(
                $"A{i}", $"action {i}", "why", new List<string>(), "M", "result",
                new List<PriorityActionLink>()))
            .ToList();
        var codeRecs = new List<FeedbackRecommendationDto>
        {
            new("C-1", "fix x", "what", "low", null, null, null, null, null, null, null, null, new List<string>()),
        };
        var studentView = new StudentRecommendationOutput(
            "summary", new List<string>(), actions,
            new StudentFeedbackBlockDto("c", codeRecs),
            null);

        var (_, metrics, _, _) = FinalResultBuilder.Build(ctx, artifact, aggregated, studentView, null,
            Array.Empty<PipelineStageReport>(), TestModels);

        Assert.Equal(1, metrics.RecommendationsTotal);
    }

    [Fact]
    public void Build_RecommendationsTotal_SumsBothFeedbackBlocks()
    {
        var ctx = new LabRuntimeContext(1, "Test Lab", LabComponentType.Code, null, null, null);
        var artifact = new Artifact(LabComponentType.Code, "application/zip", "abc", "abc",
            new[] { new ArtifactFileEntry("Program.cs", ".cs", 100, 10, false, null) },
            "0001: x", null, null, false);
        var aggregated = new AggregatedReview(
            Array.Empty<CriterionResultDto>(), Array.Empty<IssueDto>(),
            null, null, null, null,
            new LabReviewDerivedMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, "ok"),
            Array.Empty<CompactReviewIssueFact>(), Array.Empty<CompactReviewCriterionFact>());

        var codeRecs = Enumerable.Range(1, 3).Select(i => new FeedbackRecommendationDto(
            $"C-{i}", "t", "w", "low", null, null, null, null, null, null, null, null, new List<string>())).ToList();
        var reportRecs = Enumerable.Range(1, 2).Select(i => new FeedbackRecommendationDto(
            $"R-{i}", "t", "w", "low", null, null, null, null, null, null, null, null, new List<string>())).ToList();

        var studentView = new StudentRecommendationOutput(
            "summary", new List<string>(), new List<PriorityActionDto>(),
            new StudentFeedbackBlockDto("c", codeRecs),
            new StudentFeedbackBlockDto("r", reportRecs));

        var (_, metrics, _, _) = FinalResultBuilder.Build(ctx, artifact, aggregated, studentView, null,
            Array.Empty<PipelineStageReport>(), TestModels);

        Assert.Equal(5, metrics.RecommendationsTotal);
    }

    [Fact]
    public void Build_MetaModels_ExposesPerAgentModelsAndComposite()
    {
        var (ctx, artifact) = MakeBasics(LabComponentType.Code);
        var aggregated = new AggregatedReview(
            Array.Empty<CriterionResultDto>(), Array.Empty<IssueDto>(),
            null, null, null, null,
            new LabReviewDerivedMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, "ok"),
            Array.Empty<CompactReviewIssueFact>(), Array.Empty<CompactReviewCriterionFact>());

        var models = new PipelineModels("gpt-5-mini", "gpt-5-mini", "gpt-4.1-mini", "gpt-4.1-mini");
        var (json, _, _, _) = FinalResultBuilder.Build(ctx, artifact, aggregated, null, null,
            Array.Empty<PipelineStageReport>(), models);

        using var doc = JsonDocument.Parse(json);
        var meta = doc.RootElement.GetProperty("meta");
        var modelsBlock = meta.GetProperty("models");
        Assert.Equal("gpt-5-mini", modelsBlock.GetProperty("code_reviewer").GetString());
        Assert.Equal("gpt-5-mini", modelsBlock.GetProperty("report_reviewer").GetString());
        Assert.Equal("gpt-4.1-mini", modelsBlock.GetProperty("suspicion").GetString());
        Assert.Equal("gpt-4.1-mini", modelsBlock.GetProperty("recommendation").GetString());

        // Composite is stable & contains all agents
        var composite = meta.GetProperty("model").GetString()!;
        Assert.Contains("code=gpt-5-mini", composite);
        Assert.Contains("susp=gpt-4.1-mini", composite);
        Assert.Contains("reco=gpt-4.1-mini", composite);
    }

    [Fact]
    public void Build_PipelineStages_AreIncludedInJson()
    {
        var (ctx, artifact) = MakeBasics(LabComponentType.Code);
        var aggregated = new AggregatedReview(
            Array.Empty<CriterionResultDto>(), Array.Empty<IssueDto>(),
            null, null, null, null,
            new LabReviewDerivedMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, "ok"),
            Array.Empty<CompactReviewIssueFact>(), Array.Empty<CompactReviewCriterionFact>());

        var stages = new[]
        {
            new PipelineStageReport("code_reviewer", "miss", "v1"),
            new PipelineStageReport("recommendation_writer", "hit", "v2"),
        };

        var (json, _, _, _) = FinalResultBuilder.Build(ctx, artifact, aggregated, null, null, stages, TestModels);

        using var doc = JsonDocument.Parse(json);
        var arr = doc.RootElement.GetProperty("pipeline").GetProperty("stages");
        Assert.Equal(2, arr.GetArrayLength());
    }
}
