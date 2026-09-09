using EducationAssistant.Application.Labs.Rubric;
using Xunit;

namespace EducationAssistant.Application.Tests.Labs.Rubric;

public sealed class LabRubricNormalizerTests
{
    private static RubricCriterionDto Crit(
        string id = "REQ-1",
        bool enabled = true,
        string component = "code",
        string title = "Title",
        string description = "Description",
        bool required = true,
        string severity = "medium",
        string evidence = "evidence")
        => new(id, enabled, component, title, description, required, severity, evidence);

    private static LabRubricDto BuildRubric(params RubricCriterionDto[] criteria) => new(
        new RubricLabIdentityDto(1, "Lab", "Topic"),
        criteria,
        Array.Empty<RubricForbiddenPatternDto>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        null,
        Array.Empty<string>(),
        null);

    [Fact]
    public void Normalize_ValidSingleCriterion_Succeeds()
    {
        var rubric = BuildRubric(Crit());
        var result = LabRubricNormalizer.Normalize(rubric);
        Assert.True(result.IsValid);
        Assert.NotNull(result.Rubric);
        Assert.Single(result.Rubric!.Criteria);
    }

    [Fact]
    public void Normalize_DuplicateCriterionIds_Fails()
    {
        var rubric = BuildRubric(Crit("REQ-1"), Crit("REQ-1"));
        var result = LabRubricNormalizer.Normalize(rubric);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("criterion_id_duplicate"));
    }

    [Fact]
    public void Normalize_InvalidComponent_Fails()
    {
        var rubric = BuildRubric(Crit(component: "frontend"));
        var result = LabRubricNormalizer.Normalize(rubric);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("component_invalid"));
    }

    [Fact]
    public void Normalize_InvalidSeverityIfMissing_Fails()
    {
        var rubric = BuildRubric(Crit(severity: "critical"));
        var result = LabRubricNormalizer.Normalize(rubric);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("severity_if_missing_invalid"));
    }

    [Fact]
    public void Normalize_EmptyTitle_Fails()
    {
        var rubric = BuildRubric(Crit(title: "   "));
        var result = LabRubricNormalizer.Normalize(rubric);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("title_required"));
    }

    [Fact]
    public void Normalize_EmptyDescription_Fails()
    {
        var rubric = BuildRubric(Crit(description: ""));
        var result = LabRubricNormalizer.Normalize(rubric);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("description_required"));
    }

    [Fact]
    public void Normalize_AllDisabled_ProducesWarning()
    {
        var rubric = BuildRubric(Crit(enabled: false));
        var result = LabRubricNormalizer.Normalize(rubric);
        Assert.True(result.IsValid);
        Assert.Contains("all_criteria_disabled", result.Warnings);
    }

    [Fact]
    public void Normalize_NormalizesCaseAndTrim()
    {
        var rubric = BuildRubric(new RubricCriterionDto(
            "  REQ-1  ", true, "  CODE  ",
            "  Title  ", "  Description  ",
            true, "  HIGH  ", "  evidence  "));
        var result = LabRubricNormalizer.Normalize(rubric);
        Assert.True(result.IsValid);
        var c = result.Rubric!.Criteria[0];
        Assert.Equal("REQ-1", c.CriterionId);
        Assert.Equal("code", c.Component);
        Assert.Equal("high", c.SeverityIfMissing);
        Assert.Equal("Title", c.Title);
    }

    [Fact]
    public void FindBannedFields_DetectsScoreInRoot()
    {
        var json = @"{""criteria"":[],""score"":10}";
        var hits = LabRubricNormalizer.FindBannedFields(json);
        Assert.Contains("score", hits);
    }

    [Fact]
    public void FindBannedFields_DetectsBannedDeepInside()
    {
        var json = @"{""criteria"":[{""criterion_id"":""r"",""points"":7}]}";
        var hits = LabRubricNormalizer.FindBannedFields(json);
        Assert.Contains(hits, h => h.EndsWith(".points"));
    }

    [Fact]
    public void FindBannedFields_DetectsScoringPolicy()
    {
        var json = @"{""scoring_policy"":""x""}";
        var hits = LabRubricNormalizer.FindBannedFields(json);
        Assert.Contains("scoring_policy", hits);
    }
}
