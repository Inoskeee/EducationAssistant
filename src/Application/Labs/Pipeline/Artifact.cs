using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Labs.Pipeline;

public sealed record ArtifactFileEntry(
    string Path,
    string Extension,
    int SizeBytes,
    int LineCount,
    bool Skipped,
    string? SkipReason);

public sealed record Artifact(
    LabComponentType Component,
    string MediaType,
    string ArtifactHash,                 // SHA-256 hex of raw input bytes
    string NormalizedArtifactHash,       // SHA-256 hex of the normalized text body (or same as ArtifactHash for binary PDF)
    IReadOnlyList<ArtifactFileEntry> Manifest,
    string? CodeText,                    // line-numbered concatenation of source files (null if not code)
    string? ReportText,                  // extracted DOCX text (null for code or PDF binary)
    byte[]? PdfBytes,                    // raw PDF bytes (null unless mediaType=PDF)
    bool IsBinaryPdf);

