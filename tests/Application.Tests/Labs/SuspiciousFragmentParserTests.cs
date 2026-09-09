using EducationAssistant.Application.Labs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EducationAssistant.Application.Tests.Labs;

public sealed class SuspiciousFragmentParserTests
{
    private static readonly NullLogger<object> Logger = NullLogger<object>.Instance;

    private static string Wrap(string fragments)
        => $@"{{""teacher_view"":{{""suspicious_fragments"":[{fragments}]}}}}";

    private static string Frag(
        string level,
        string type = "code",
        string category = "style_shift",
        string? file = "main.cpp",
        int? lineStart = 10,
        int? lineEnd = 20,
        string[]? signals = null,
        string[]? teacherQuestions = null)
    {
        var loc = $@"""location"":{{""file"":{Json(file)},""function"":null,""line_start"":{Json(lineStart)},""line_end"":{Json(lineEnd)},""section"":null,""page"":null}}";
        var sig = $@"""signals"":[{string.Join(",", (signals ?? []).Select(s => $@"""{s}"""))}]";
        var q   = $@"""teacher_questions"":[{string.Join(",", (teacherQuestions ?? []).Select(s => $@"""{s}"""))}]";
        return $@"{{""type"":""{type}"",""category"":""{category}"",""confidence_level"":""{level}"",""reason"":""Test reason"",""excerpt"":""Test excerpt"",{loc},{sig},{q}}}";
    }

    private static string Json(string? s) => s is null ? "null" : $@"""{s}""";
    private static string Json(int? i) => i?.ToString() ?? "null";

    // ── Happy path ────────────────────────────────────────────────────────────

    [Fact]
    public void Parse_ValidHighConfidenceFragment_ReturnsOkWithLevelAndNumeric()
    {
        var result = SuspiciousFragmentParser.Parse(Wrap(Frag("high")), threshold: 0.72, maxCount: 20, Logger);

        Assert.Equal(SuspiciousFragmentReasonCodes.OkWithFragments, result.ReasonCode);
        Assert.Single(result.Fragments);
        var f = result.Fragments[0];
        Assert.Equal("code",        f.FragmentType);
        Assert.Equal("style_shift", f.Category);
        Assert.Equal("high",        f.ConfidenceLevel);
        Assert.Equal(0.88m,         f.Confidence);
        Assert.Equal("Test reason", f.Reason);
        Assert.Equal("Test excerpt",f.Excerpt);
        Assert.Equal("main.cpp",    f.FilePath);
        Assert.Equal(10,            f.LineStart);
        Assert.Equal(20,            f.LineEnd);
    }

    [Fact]
    public void Parse_LevelMediumMapsTo072()
    {
        var r = SuspiciousFragmentParser.Parse(Wrap(Frag("medium")), 0.65, 20, Logger);
        Assert.Single(r.Fragments);
        Assert.Equal("medium", r.Fragments[0].ConfidenceLevel);
        Assert.Equal(0.72m, r.Fragments[0].Confidence);
    }

    [Fact]
    public void Parse_LevelLowMapsTo060_FilteredByDefaultThreshold()
    {
        var r = SuspiciousFragmentParser.Parse(Wrap(Frag("low")), 0.72, 20, Logger);
        Assert.Equal(SuspiciousFragmentReasonCodes.EmptyAfterThreshold, r.ReasonCode);
    }

    // ── Reason codes ─────────────────────────────────────────────────────────

    [Fact]
    public void Parse_NoTeacherView_ReasonTeacherViewMissing()
    {
        var r = SuspiciousFragmentParser.Parse(@"{""meta"":{""schema_version"":""3.0""}}", 0.72, 20, Logger);
        Assert.Equal(SuspiciousFragmentReasonCodes.ParseErrorTeacherViewMissing, r.ReasonCode);
        Assert.Empty(r.Fragments);
    }

    [Fact]
    public void Parse_EmptyFragmentsArray_ReasonEmptyModelOutput()
    {
        var r = SuspiciousFragmentParser.Parse(@"{""teacher_view"":{""suspicious_fragments"":[]}}", 0.72, 20, Logger);
        Assert.Equal(SuspiciousFragmentReasonCodes.OkEmptyModelOutput, r.ReasonCode);
    }

    [Fact]
    public void Parse_MissingFragmentsKey_ReasonEmptyModelOutput()
    {
        var r = SuspiciousFragmentParser.Parse(@"{""teacher_view"":{}}", 0.72, 20, Logger);
        Assert.Equal(SuspiciousFragmentReasonCodes.OkEmptyModelOutput, r.ReasonCode);
    }

    [Fact]
    public void Parse_AllBelowThreshold_ReasonEmptyAfterThreshold()
    {
        var json = Wrap(string.Join(",", Frag("low"), Frag("low"), Frag("low")));
        var r = SuspiciousFragmentParser.Parse(json, 0.72, 20, Logger);
        Assert.Equal(SuspiciousFragmentReasonCodes.EmptyAfterThreshold, r.ReasonCode);
        Assert.Equal(3, r.RawCount);
        Assert.Equal(3, r.ParsedCount);
    }

    [Fact]
    public void Parse_MalformedJson_ReasonParseError()
    {
        var r = SuspiciousFragmentParser.Parse("NOT JSON", 0.72, 20, Logger);
        Assert.Equal(SuspiciousFragmentReasonCodes.ParseError, r.ReasonCode);
    }

    // ── Fragments without confidence_level are skipped (not crashing the array) ─

    [Fact]
    public void Parse_FragmentMissingConfidenceLevel_Skipped()
    {
        var broken = @"{""type"":""code"",""category"":""style_shift"",""reason"":""r"",""excerpt"":""e""}";
        var valid  = Frag("high", category: "llm_pattern");
        var r = SuspiciousFragmentParser.Parse(Wrap($"{broken},{valid}"), 0.72, 20, Logger);

        Assert.Equal(SuspiciousFragmentReasonCodes.OkWithFragments, r.ReasonCode);
        Assert.Single(r.Fragments);
        Assert.Equal("llm_pattern", r.Fragments[0].Category);
        Assert.Equal(2, r.RawCount);
        Assert.Equal(1, r.ParsedCount);
    }

    // ── Sorting / max count ──────────────────────────────────────────────────

    [Fact]
    public void Parse_SortedByConfidenceDescending()
    {
        var json = Wrap(string.Join(",",
            Frag("medium", file: "b"),
            Frag("high",   file: "a"),
            Frag("medium", file: "c")));

        var r = SuspiciousFragmentParser.Parse(json, 0.65, 20, Logger);

        Assert.Equal(3, r.Fragments.Count);
        Assert.Equal("high", r.Fragments[0].ConfidenceLevel);
        // Medium fragments are tie-broken by file path, then line.
        Assert.Equal("medium", r.Fragments[1].ConfidenceLevel);
        Assert.Equal("medium", r.Fragments[2].ConfidenceLevel);
        Assert.Equal("b", r.Fragments[1].FilePath);
        Assert.Equal("c", r.Fragments[2].FilePath);
    }

    [Fact]
    public void Parse_ExceedsMaxCount_TruncatedToTop()
    {
        var fragments = string.Join(",", Enumerable.Range(0, 10).Select(_ => Frag("high")));
        var r = SuspiciousFragmentParser.Parse(Wrap(fragments), 0.65, 3, Logger);
        Assert.Equal(3, r.Fragments.Count);
    }

    // ── teacher_questions + signals ──────────────────────────────────────────

    [Fact]
    public void Parse_TeacherQuestions_ParsedCorrectly()
    {
        var r = SuspiciousFragmentParser.Parse(
            Wrap(Frag("high", teacherQuestions:
                ["Объясните инвариант в ветке index == _count.", "Какова асимптотика метода?"])),
            0.72, 20, Logger);

        Assert.Single(r.Fragments);
        Assert.NotNull(r.Fragments[0].TeacherQuestions);
        Assert.Equal(2, r.Fragments[0].TeacherQuestions!.Count);
    }

    [Fact]
    public void Parse_Signals_ParsedCorrectly()
    {
        var r = SuspiciousFragmentParser.Parse(
            Wrap(Frag("high", signals: ["style_shift", "complexity_spike"])),
            0.72, 20, Logger);

        Assert.Single(r.Fragments);
        Assert.NotNull(r.Fragments[0].Signals);
        Assert.Equal(2, r.Fragments[0].Signals!.Count);
        Assert.Contains("style_shift", r.Fragments[0].Signals!);
    }

    [Fact]
    public void Parse_EmptyArrays_ReturnNull()
    {
        var r = SuspiciousFragmentParser.Parse(Wrap(Frag("high")), 0.72, 20, Logger);
        Assert.Null(r.Fragments[0].TeacherQuestions);
        Assert.Null(r.Fragments[0].Signals);
    }

    // ── Truncation ────────────────────────────────────────────────────────────

    [Fact]
    public void Parse_LongExcerpt_TruncatedTo5000()
    {
        var longExcerpt = new string('x', 6000);
        var json = $@"{{""teacher_view"":{{""suspicious_fragments"":[{{""type"":""code"",""category"":""style_shift"",""confidence_level"":""high"",""reason"":""r"",""excerpt"":""{longExcerpt}""}}]}}}}";

        var r = SuspiciousFragmentParser.Parse(json, 0.72, 20, Logger);

        Assert.Single(r.Fragments);
        Assert.Equal(5000, r.Fragments[0].Excerpt.Length);
    }

    // ── Report-style fragment with section/page ──────────────────────────────

    [Fact]
    public void Parse_ReportLocationWithSectionAndPage()
    {
        var json = @"{""teacher_view"":{""suspicious_fragments"":[{""type"":""report"",""category"":""llm_pattern"",""confidence_level"":""high"",""reason"":""r"",""excerpt"":""e"",""location"":{""file"":null,""function"":null,""line_start"":null,""line_end"":null,""section"":""Введение"",""page"":3}}]}}";

        var r = SuspiciousFragmentParser.Parse(json, 0.72, 20, Logger);

        Assert.Single(r.Fragments);
        Assert.Equal("report", r.Fragments[0].FragmentType);
        Assert.Null(r.Fragments[0].FilePath);
        Assert.Null(r.Fragments[0].LineStart);
        Assert.Equal("Введение", r.Fragments[0].Section);
        Assert.Equal(3, r.Fragments[0].Page);
    }

    // ── LevelToNumeric ────────────────────────────────────────────────────────

    [Theory]
    [InlineData("high",   "0.88")]
    [InlineData("medium", "0.72")]
    [InlineData("low",    "0.60")]
    [InlineData("bogus",  "0.60")]
    public void LevelToNumeric_MapsCorrectly(string level, string expectedDecimal)
    {
        var expected = decimal.Parse(expectedDecimal, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, SuspiciousFragmentParser.LevelToNumeric(level));
    }
}
