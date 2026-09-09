namespace EducationAssistant.Application.Analytics;

public sealed class TopicWeaknessWeightsOptions
{
    public const string Section = "TopicWeaknessWeights";

    // Student weakness score weights (must sum to ~1)
    public double Severity { get; set; } = 0.5;
    public double Recurrence { get; set; } = 0.3;
    public double RecentTrend { get; set; } = 0.2;

    // Group impact score weights (must sum to ~1)
    public double GroupShareAffected { get; set; } = 0.5;
    public double GroupAverageSeverity { get; set; } = 0.3;
    public double GroupTrendContribution { get; set; } = 0.2;
}
