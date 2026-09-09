namespace EducationAssistant.Domain.Labs;

/// <summary>
/// Per-student, per-lab extra attempt grant. Allows teacher to manually extend
/// the attempt limit without changing the global DefaultMaxAttempts of the lab.
/// effectiveAttempts = lab.DefaultMaxAttempts + (allowance?.ExtraAttempts ?? 0)
/// </summary>
public sealed class LabAttemptAllowance
{
    private LabAttemptAllowance() { }

    public int Id { get; private set; }
    public int LaboratoryWorkId { get; private set; }
    public int StudentUserId { get; private set; }
    public int ExtraAttempts { get; private set; }
    public string? Reason { get; private set; }
    public int CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static LabAttemptAllowance Create(
        int laboratoryWorkId,
        int studentUserId,
        int extraAttempts,
        int createdByUserId,
        string? reason = null) =>
        new()
        {
            LaboratoryWorkId = laboratoryWorkId,
            StudentUserId = studentUserId,
            ExtraAttempts = extraAttempts,
            CreatedByUserId = createdByUserId,
            Reason = reason,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
}
