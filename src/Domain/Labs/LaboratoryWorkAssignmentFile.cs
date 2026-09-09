namespace EducationAssistant.Domain.Labs;

public sealed class LaboratoryWorkAssignmentFile
{
    private LaboratoryWorkAssignmentFile() { }

    public int Id { get; private set; }
    public int LaboratoryWorkId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public byte[] Content { get; private set; } = Array.Empty<byte>();
    public string? ContentHash { get; private set; }
    public DateTimeOffset UploadedAtUtc { get; private set; }

    // Navigation property
    public LaboratoryWork LaboratoryWork { get; private set; } = null!;

    public void Replace(string fileName, string contentType, long sizeBytes, byte[] content)
    {
        FileName = fileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Content = content;
        ContentHash = ComputeHash(content);
        UploadedAtUtc = DateTimeOffset.UtcNow;
    }

    public static LaboratoryWorkAssignmentFile Create(
        int laboratoryWorkId,
        string fileName,
        string contentType,
        long sizeBytes,
        byte[] content) =>
        new()
        {
            LaboratoryWorkId = laboratoryWorkId,
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            Content = content,
            ContentHash = ComputeHash(content),
            UploadedAtUtc = DateTimeOffset.UtcNow,
        };

    private static string ComputeHash(byte[] bytes)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
