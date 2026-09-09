using System.Text.Json;
using EducationAssistant.Application.Labs.Rubric;
using Xunit;

namespace EducationAssistant.Application.Tests.Labs.Rubric;

public sealed class LabRubricDocumentTests
{
    [Fact]
    public void Parse_LegacyJsonWithoutEnabled_DefaultsEnabledToTrue()
    {
        var json = @"
        {
          ""lab_identity"": { ""number"": 1, ""title"": ""Lab"", ""topic"": ""arrays"" },
          ""criteria"": [
            {
              ""criterion_id"": ""REQ-1"",
              ""component"": ""code"",
              ""title"": ""T"",
              ""description"": ""D"",
              ""required"": true,
              ""severity_if_missing"": ""high"",
              ""evidence_expectation"": ""E""
            }
          ]
        }";

        var dto = LabRubricDocument.Parse(json);
        Assert.Single(dto.Criteria);
        Assert.True(dto.Criteria[0].Enabled);
    }

    [Fact]
    public void Parse_RespectsExplicitEnabledFalse()
    {
        var json = @"
        {
          ""criteria"": [
            { ""criterion_id"": ""REQ-1"", ""enabled"": false, ""component"": ""code"",
              ""title"": ""T"", ""description"": ""D"", ""required"": true,
              ""severity_if_missing"": ""high"", ""evidence_expectation"": ""E"" }
          ]
        }";
        var dto = LabRubricDocument.Parse(json);
        Assert.False(dto.Criteria[0].Enabled);
    }

    [Fact]
    public void Serialize_RoundTrip_PreservesFields()
    {
        var original = new LabRubricDto(
            new RubricLabIdentityDto(2, "Lab2", "Topic"),
            new[]
            {
                new RubricCriterionDto("REQ-1", true,  "code",   "T1", "D1", true,  "low",    "E1"),
                new RubricCriterionDto("REQ-2", false, "report", "T2", "D2", false, "medium", "E2"),
            },
            new[]
            {
                new RubricForbiddenPatternDto("BAD-1", "code", "P1", "high", "DescBad"),
            },
            new[] { "test1", "test2" },
            new[] { "rep1" },
            "vrules",
            new[] { "fail1" },
            "grading note");

        var json = LabRubricDocument.Serialize(original);
        var parsed = LabRubricDocument.Parse(json);

        Assert.Equal(2, parsed.LabIdentity.Number);
        Assert.Equal("Lab2", parsed.LabIdentity.Title);
        Assert.Equal(2, parsed.Criteria.Count);
        Assert.False(parsed.Criteria[1].Enabled);
        Assert.Single(parsed.ForbiddenOrWrongPatterns);
        Assert.Equal(2, parsed.TestingRequirements.Count);
        Assert.Equal("vrules", parsed.VariantRules);
        Assert.Equal("grading note", parsed.TeacherGradingNote);
    }

    [Fact]
    public void Serialize_UsesSnakeCaseKeys()
    {
        var rubric = new LabRubricDto(
            new RubricLabIdentityDto(1, "L", null),
            new[] { new RubricCriterionDto("REQ-1", true, "code", "T", "D", true, "low", "E") },
            Array.Empty<RubricForbiddenPatternDto>(),
            Array.Empty<string>(), Array.Empty<string>(), null, Array.Empty<string>(), null);
        var json = LabRubricDocument.Serialize(rubric);
        Assert.Contains("\"criterion_id\"", json);
        Assert.Contains("\"severity_if_missing\"", json);
        Assert.Contains("\"evidence_expectation\"", json);
        Assert.DoesNotContain("\"criterionId\"", json);
    }

    [Fact]
    public void ContentHash_ChangesAfterModification()
    {
        var rubric = new LabRubricDto(
            new RubricLabIdentityDto(1, "L", null),
            new[] { new RubricCriterionDto("REQ-1", true, "code", "T", "D", true, "low", "E") },
            Array.Empty<RubricForbiddenPatternDto>(),
            Array.Empty<string>(), Array.Empty<string>(), null, Array.Empty<string>(), null);
        var hash1 = LabRubricDocument.ComputeContentHash(LabRubricDocument.Serialize(rubric));

        var modified = rubric with { Criteria = new[] { rubric.Criteria[0] with { Enabled = false } } };
        var hash2 = LabRubricDocument.ComputeContentHash(LabRubricDocument.Serialize(modified));

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void Parse_EmptyOrNull_Throws()
    {
        Assert.Throws<JsonException>(() => LabRubricDocument.Parse(""));
    }
}
