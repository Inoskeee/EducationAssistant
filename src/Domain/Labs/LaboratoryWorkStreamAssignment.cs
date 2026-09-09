using AcademicStream = EducationAssistant.Domain.Education.Stream;

namespace EducationAssistant.Domain.Labs;

public sealed class LaboratoryWorkStreamAssignment
{
    private LaboratoryWorkStreamAssignment() { }

    public int Id { get; private set; }
    public int LaboratoryWorkId { get; private set; }
    public int StreamId { get; private set; }
    public DateTimeOffset AssignedAtUtc { get; private set; }

    // Navigation properties
    public LaboratoryWork LaboratoryWork { get; private set; } = null!;
    public AcademicStream Stream { get; private set; } = null!;

    public static LaboratoryWorkStreamAssignment Create(int laboratoryWorkId, int streamId) =>
        new()
        {
            LaboratoryWorkId = laboratoryWorkId,
            StreamId = streamId,
            AssignedAtUtc = DateTimeOffset.UtcNow,
        };
}
