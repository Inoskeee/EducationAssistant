namespace EducationAssistant.Domain.Education;

public sealed class TeacherStudentGroupAssignment
{
    private TeacherStudentGroupAssignment() { }

    public int Id { get; private set; }

    public int TeacherUserId { get; private set; }

    public int StudentGroupId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static TeacherStudentGroupAssignment Create(int teacherUserId, int studentGroupId, DateTimeOffset createdAtUtc)
        => new()
        {
            TeacherUserId = teacherUserId,
            StudentGroupId = studentGroupId,
            CreatedAtUtc = createdAtUtc,
        };
}
