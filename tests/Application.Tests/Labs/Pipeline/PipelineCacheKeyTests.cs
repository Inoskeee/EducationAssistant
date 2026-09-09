using EducationAssistant.Application.Labs.Pipeline;
using Xunit;

namespace EducationAssistant.Application.Tests.Labs.Pipeline;

public sealed class PipelineCacheKeyTests
{
    [Fact]
    public void ForFinal_SameInputs_ProducesSameKey()
    {
        var a = PipelineCacheKey.ForFinal(1, "code", "art_hash", "rub_fp", "tp", "v1", "o4-mini", "standard");
        var b = PipelineCacheKey.ForFinal(1, "code", "art_hash", "rub_fp", "tp", "v1", "o4-mini", "standard");
        Assert.Equal(a, b);
    }

    [Fact]
    public void ForFinal_DifferentRubric_ProducesDifferentKey()
    {
        var a = PipelineCacheKey.ForFinal(1, "code", "ah", "rub_fp1", "tp", "v1", "m", "standard");
        var b = PipelineCacheKey.ForFinal(1, "code", "ah", "rub_fp2", "tp", "v1", "m", "standard");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ForFinal_DifferentPromptVersion_ProducesDifferentKey()
    {
        var a = PipelineCacheKey.ForFinal(1, "code", "ah", "rfp", "tp", "v1", "m", "standard");
        var b = PipelineCacheKey.ForFinal(1, "code", "ah", "rfp", "tp", "v2", "m", "standard");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ForFinal_DifferentModel_ProducesDifferentKey()
    {
        var a = PipelineCacheKey.ForFinal(1, "code", "ah", "rfp", "tp", "v1", "model-a", "standard");
        var b = PipelineCacheKey.ForFinal(1, "code", "ah", "rfp", "tp", "v1", "model-b", "standard");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ForFinal_DifferentProfile_ProducesDifferentKey()
    {
        var a = PipelineCacheKey.ForFinal(1, "code", "ah", "rfp", "tp", "v1", "m", "standard");
        var b = PipelineCacheKey.ForFinal(1, "code", "ah", "rfp", "tp", "v1", "m", "deep");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ForStage_DifferentInputHash_ProducesDifferentKey()
    {
        var a = PipelineCacheKey.ForStage("code_reviewer", 1, "code", "ah", "ih1", "v1", "m", "standard");
        var b = PipelineCacheKey.ForStage("code_reviewer", 1, "code", "ah", "ih2", "v1", "m", "standard");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ForStage_FinalAndStage_KeysCanCollide_AreActuallyDistinct()
    {
        // Domain prefix ("final" vs "stage") prevents collisions.
        var final = PipelineCacheKey.ForFinal(1, "code", "ah", "rfp", "tp", "v1", "m", "standard");
        var stage = PipelineCacheKey.ForStage("final", 1, "code", "ah", "ah", "v1", "m", "standard");
        Assert.NotEqual(final, stage);
    }
}
