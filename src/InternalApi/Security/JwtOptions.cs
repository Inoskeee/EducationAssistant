using System.ComponentModel.DataAnnotations;

namespace EducationAssistant.InternalApi.Security;

public sealed class JwtOptions
{
    [Required]
    public string Issuer { get; init; } = "EducationAssistant";

    [Required]
    public string Audience { get; init; } = "InternalApi";

    [Required]
    [MinLength(32, ErrorMessage = "Jwt:SigningKey must be at least 32 characters.")]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 1440)]
    public int ExpiresMinutes { get; init; } = 60;
}
