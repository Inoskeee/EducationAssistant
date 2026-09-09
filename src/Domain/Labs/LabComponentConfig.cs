namespace EducationAssistant.Domain.Labs;

public sealed class LabComponentConfig
{
    private LabComponentConfig() { }

    public int Id { get; private set; }
    public int LaboratoryWorkId { get; private set; }
    public bool CodeEnabled { get; private set; }
    public bool ReportEnabled { get; private set; }

    public LaboratoryWork? LaboratoryWork { get; private set; }

    public static LabComponentConfig Create(int labId, bool codeEnabled, bool reportEnabled)
    {
        if (!codeEnabled && !reportEnabled)
            throw new ArgumentException("At least one component must be enabled");

        return new LabComponentConfig
        {
            LaboratoryWorkId = labId,
            CodeEnabled = codeEnabled,
            ReportEnabled = reportEnabled,
        };
    }

    public void Update(bool codeEnabled, bool reportEnabled)
    {
        if (!codeEnabled && !reportEnabled)
            throw new ArgumentException("At least one component must be enabled");
        CodeEnabled = codeEnabled;
        ReportEnabled = reportEnabled;
    }
}
