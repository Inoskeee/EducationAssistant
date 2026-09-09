using System.Text.Json;
using EducationAssistant.Application.Labs.Rubric;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EducationAssistant.Application.Tests.Labs.Rubric;

public sealed class LabRubricRuntimeFilterTests
{
    [Fact]
    public void FilterEnabledCriteria_RemovesDisabled_AndStripsEnabledKey()
    {
        var json = @"
        {
          ""criteria"": [
            { ""criterion_id"": ""REQ-1"", ""enabled"": true,  ""title"": ""A"" },
            { ""criterion_id"": ""REQ-2"", ""enabled"": false, ""title"": ""B"" },
            { ""criterion_id"": ""REQ-3"",                       ""title"": ""C"" }
          ]
        }";

        var filtered = LabRubricRuntimeFilter.FilterEnabledCriteria(json, NullLogger.Instance);
        Assert.NotNull(filtered);

        using var doc = JsonDocument.Parse(filtered!);
        var arr = doc.RootElement.GetProperty("criteria");
        Assert.Equal(2, arr.GetArrayLength());

        var ids = new List<string>();
        foreach (var c in arr.EnumerateArray())
        {
            ids.Add(c.GetProperty("criterion_id").GetString()!);
            Assert.False(c.TryGetProperty("enabled", out _));
        }
        Assert.Contains("REQ-1", ids);
        Assert.Contains("REQ-3", ids);
        Assert.DoesNotContain("REQ-2", ids);
    }

    [Fact]
    public void FilterEnabledCriteria_NullOrEmpty_ReturnsInputUnchanged()
    {
        Assert.Null(LabRubricRuntimeFilter.FilterEnabledCriteria(null, NullLogger.Instance));
        Assert.Equal("", LabRubricRuntimeFilter.FilterEnabledCriteria("", NullLogger.Instance));
    }

    [Fact]
    public void FilterEnabledCriteria_MalformedJson_FallsBackToOriginal()
    {
        const string broken = "{not valid";
        var result = LabRubricRuntimeFilter.FilterEnabledCriteria(broken, NullLogger.Instance);
        Assert.Equal(broken, result);
    }

    [Fact]
    public void FilterByComponent_Code_KeepsCodeAndBoth_DropsReport_AndRemovesReportRequirements()
    {
        var json = @"
        {
          ""criteria"": [
            { ""criterion_id"": ""REQ-1"", ""component"": ""code"",   ""title"": ""A"" },
            { ""criterion_id"": ""REQ-2"", ""component"": ""report"", ""title"": ""B"" },
            { ""criterion_id"": ""REQ-3"", ""component"": ""both"",   ""title"": ""C"" },
            { ""criterion_id"": ""REQ-4"",                              ""title"": ""D"" }
          ],
          ""forbidden_or_wrong_patterns"": [
            { ""pattern_id"": ""BAD-1"", ""component"": ""code"",   ""title"": ""x"" },
            { ""pattern_id"": ""BAD-2"", ""component"": ""report"", ""title"": ""y"" }
          ],
          ""testing_requirements"": [""tr1""],
          ""report_requirements"": [""rr1""]
        }";

        var filtered = LabRubricRuntimeFilter.FilterByComponent(json, "code", NullLogger.Instance);
        Assert.NotNull(filtered);

        using var doc = JsonDocument.Parse(filtered!);
        var ids = doc.RootElement.GetProperty("criteria").EnumerateArray()
            .Select(e => e.GetProperty("criterion_id").GetString()!).ToList();
        Assert.Equal(new[] { "REQ-1", "REQ-3", "REQ-4" }, ids);

        var patterns = doc.RootElement.GetProperty("forbidden_or_wrong_patterns").EnumerateArray()
            .Select(e => e.GetProperty("pattern_id").GetString()!).ToList();
        Assert.Equal(new[] { "BAD-1" }, patterns);

        Assert.True(doc.RootElement.TryGetProperty("testing_requirements", out _));
        Assert.False(doc.RootElement.TryGetProperty("report_requirements", out _));
    }

    [Fact]
    public void FilterByComponent_Report_KeepsReportAndBoth_DropsCode_AndRemovesTestingRequirements()
    {
        var json = @"
        {
          ""criteria"": [
            { ""criterion_id"": ""REQ-1"", ""component"": ""code"",   ""title"": ""A"" },
            { ""criterion_id"": ""REQ-2"", ""component"": ""report"", ""title"": ""B"" },
            { ""criterion_id"": ""REQ-3"", ""component"": ""both"",   ""title"": ""C"" }
          ],
          ""testing_requirements"": [""tr1""],
          ""report_requirements"": [""rr1""]
        }";

        var filtered = LabRubricRuntimeFilter.FilterByComponent(json, "report", NullLogger.Instance);
        Assert.NotNull(filtered);

        using var doc = JsonDocument.Parse(filtered!);
        var ids = doc.RootElement.GetProperty("criteria").EnumerateArray()
            .Select(e => e.GetProperty("criterion_id").GetString()!).ToList();
        Assert.Equal(new[] { "REQ-2", "REQ-3" }, ids);

        Assert.False(doc.RootElement.TryGetProperty("testing_requirements", out _));
        Assert.True(doc.RootElement.TryGetProperty("report_requirements", out _));
    }

    [Fact]
    public void FilterByComponent_NullComponent_ReturnsInputUnchanged()
    {
        const string json = @"{""criteria"":[{""criterion_id"":""X"",""component"":""report""}]}";
        Assert.Equal(json, LabRubricRuntimeFilter.FilterByComponent(json, null, NullLogger.Instance));
    }

    [Fact]
    public void FilterByComponent_UnknownComponent_ReturnsInputUnchanged()
    {
        const string json = @"{""criteria"":[{""criterion_id"":""X"",""component"":""report""}]}";
        Assert.Equal(json, LabRubricRuntimeFilter.FilterByComponent(json, "weird", NullLogger.Instance));
    }

    [Fact]
    public void FilterByComponent_MalformedJson_FallsBackToOriginal()
    {
        const string broken = "{not valid";
        Assert.Equal(broken, LabRubricRuntimeFilter.FilterByComponent(broken, "code", NullLogger.Instance));
    }

    [Fact]
    public void FilterByComponent_NullOrEmpty_ReturnsInputUnchanged()
    {
        Assert.Null(LabRubricRuntimeFilter.FilterByComponent(null, "code", NullLogger.Instance));
        Assert.Equal("", LabRubricRuntimeFilter.FilterByComponent("", "code", NullLogger.Instance));
    }

    [Fact]
    public void FilterByComponent_CaseInsensitive_TreatsCodeUppercaseAsCode()
    {
        const string json = @"{""criteria"":[
            {""criterion_id"":""A"",""component"":""CODE""},
            {""criterion_id"":""B"",""component"":""Report""}
        ]}";
        var filtered = LabRubricRuntimeFilter.FilterByComponent(json, "code", NullLogger.Instance);
        using var doc = JsonDocument.Parse(filtered!);
        var ids = doc.RootElement.GetProperty("criteria").EnumerateArray()
            .Select(e => e.GetProperty("criterion_id").GetString()!).ToList();
        Assert.Equal(new[] { "A" }, ids);
    }
}
