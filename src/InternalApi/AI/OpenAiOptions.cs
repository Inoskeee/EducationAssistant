using System.ComponentModel.DataAnnotations;

namespace EducationAssistant.InternalApi.AI;

public sealed class OpenAiOptions
{
    [Required]
    public string ApiKey { get; set; } = string.Empty;

    [Required]
    public string Model { get; set; } = "gpt-4o";

    public string? CodeReviewerModel { get; set; }
    public string? ReportReviewerModel { get; set; }
    public string? SuspicionModel { get; set; }
    public string? RecommendationModel { get; set; }

    public string ResolveCodeReviewerModel() => string.IsNullOrWhiteSpace(CodeReviewerModel) ? Model : CodeReviewerModel;
    public string ResolveReportReviewerModel() => string.IsNullOrWhiteSpace(ReportReviewerModel) ? Model : ReportReviewerModel;
    public string ResolveSuspicionModel() => string.IsNullOrWhiteSpace(SuspicionModel) ? Model : SuspicionModel;
    public string ResolveRecommendationModel() => string.IsNullOrWhiteSpace(RecommendationModel) ? Model : RecommendationModel;
}
