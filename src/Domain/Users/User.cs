using EducationAssistant.Domain.Education;
using AcademicStream = EducationAssistant.Domain.Education.Stream;

namespace EducationAssistant.Domain.Users;

/// <summary>
/// Domain user. Authentication is based on <see cref="PasswordHash"/>.
/// Email is the unique login.
/// </summary>
public sealed class User
{
    // EF Core requires parameterless constructor
    private User() { }

    public int Id { get; set; }

    public string Email { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Surname { get; private set; } = string.Empty;

    public string Patronymic { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public int? StreamId { get; private set; }

    public int? StudentGroupId { get; private set; }

    // Navigation properties (optional, loaded on demand)
    public AcademicStream? Stream { get; private set; }
    public StudentGroup? StudentGroup { get; private set; }

    public static User Create(
        string email,
        string passwordHash,
        string name,
        string surname,
        string patronymic,
        UserRole role,
        DateTimeOffset createdAt,
        int? streamId = null,
        int? studentGroupId = null)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required", nameof(email));
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("PasswordHash is required", nameof(passwordHash));
        if (role is UserRole.None)
            throw new ArgumentException("Role is required", nameof(role));
        if (role == UserRole.Student && (streamId is null || studentGroupId is null))
            throw new ArgumentException("Student must be assigned to a stream and a group");
        if (role != UserRole.Student && (streamId is not null || studentGroupId is not null))
            throw new ArgumentException("Stream and group must be null for non-student users");

        return new User
        {
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            Name = (name ?? string.Empty).Trim(),
            Surname = (surname ?? string.Empty).Trim(),
            Patronymic = (patronymic ?? string.Empty).Trim(),
            Role = role,
            CreatedAt = createdAt,
            StreamId = streamId,
            StudentGroupId = studentGroupId,
        };
    }

    public void ChangeRole(UserRole role)
    {
        if (role is UserRole.None)
            throw new ArgumentException("Role is required", nameof(role));
        Role = role;
    }
}
