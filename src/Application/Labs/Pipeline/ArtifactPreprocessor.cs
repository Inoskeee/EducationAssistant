using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using EducationAssistant.Domain.Labs;
using Microsoft.Extensions.Logging;

namespace EducationAssistant.Application.Labs.Pipeline;

public interface IArtifactPreprocessor
{
    Artifact Preprocess(byte[] fileBytes, string mediaType, LabComponentType component);
}

public sealed class ArtifactPreprocessor : IArtifactPreprocessor
{
    public const string MediaTypePdf = "application/pdf";
    public const string MediaTypeDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    public const string MediaTypeZip = "application/zip";

    private static readonly HashSet<string> CodeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".js", ".ts", ".tsx", ".jsx", ".py", ".java", ".cpp", ".cc", ".cxx", ".c", ".h", ".hpp",
        ".go", ".rb", ".php", ".swift", ".kt", ".rs", ".scala", ".sql",
        ".html", ".css", ".scss", ".xml", ".json", ".yaml", ".yml", ".md", ".txt",
        ".sh", ".bat", ".ps1", ".r", ".m", ".vb", ".fs",
    };

    private readonly LabAnalysisPipelineOptions _options;
    private readonly ILogger<ArtifactPreprocessor> _logger;
    private readonly IDocxTextExtractor _docx;

    public ArtifactPreprocessor(
        LabAnalysisPipelineOptions options,
        IDocxTextExtractor docx,
        ILogger<ArtifactPreprocessor> logger)
    {
        _options = options;
        _docx = docx;
        _logger = logger;
    }

    public Artifact Preprocess(byte[] fileBytes, string mediaType, LabComponentType component)
    {
        var artifactHash = ComputeSha256Hex(fileBytes);

        // Code component: always a ZIP archive (unreadable archives yield an explanatory placeholder + empty manifest).
        if (component == LabComponentType.Code)
        {
            var (codeText, manifest) = ExtractCodeArchive(fileBytes);
            var normalizedHash = ComputeSha256Hex(Encoding.UTF8.GetBytes(codeText));
            return new Artifact(
                component, mediaType, artifactHash, normalizedHash,
                manifest, codeText, ReportText: null, PdfBytes: null, IsBinaryPdf: false);
        }

        // Report component: PDF (binary), DOCX (text) or plain text.
        if (mediaType == MediaTypePdf)
        {
            var manifest = new List<ArtifactFileEntry>
            {
                new("document.pdf", ".pdf", fileBytes.Length, LineCount: 0, Skipped: false, SkipReason: null),
            };
            return new Artifact(
                component, mediaType, artifactHash, artifactHash,
                manifest, CodeText: null, ReportText: null, PdfBytes: fileBytes, IsBinaryPdf: true);
        }

        if (mediaType == MediaTypeDocx)
        {
            var text = _docx.Extract(fileBytes);
            var truncated = Truncate(text, _options.MaxReportTextChars);
            var normalizedHash = ComputeSha256Hex(Encoding.UTF8.GetBytes(truncated));
            var manifest = new List<ArtifactFileEntry>
            {
                new("document.docx", ".docx", fileBytes.Length, CountLines(truncated), Skipped: false, SkipReason: null),
            };
            return new Artifact(
                component, mediaType, artifactHash, normalizedHash,
                manifest, CodeText: null, ReportText: truncated, PdfBytes: null, IsBinaryPdf: false);
        }

        // Plain text fallback.
        var rawText = SafeUtf8(fileBytes);
        var trimmedText = Truncate(rawText, _options.MaxReportTextChars);
        return new Artifact(
            component, mediaType, artifactHash,
            ComputeSha256Hex(Encoding.UTF8.GetBytes(trimmedText)),
            new List<ArtifactFileEntry>
            {
                new("document.txt", ".txt", fileBytes.Length, CountLines(trimmedText), Skipped: false, SkipReason: null),
            },
            CodeText: null, ReportText: trimmedText, PdfBytes: null, IsBinaryPdf: false);
    }

    private (string codeText, List<ArtifactFileEntry> manifest) ExtractCodeArchive(byte[] zipBytes)
    {
        var manifest = new List<ArtifactFileEntry>();
        var sb = new StringBuilder();
        long totalChars = 0;

        ZipArchive archive;
        try
        {
            archive = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ArtifactPreprocessor: failed to open ZIP archive");
            return ("[Не удалось открыть ZIP-архив]", manifest);
        }

        using (archive)
        {
            // Stable ordering by full path — required for deterministic artifact_hash.
            var entries = archive.Entries
                .Where(e => !string.IsNullOrEmpty(e.Name) && e.Length > 0)
                .OrderBy(e => e.FullName, StringComparer.Ordinal)
                .ToList();

            foreach (var entry in entries)
            {
                if (manifest.Count(m => !m.Skipped) >= _options.MaxFilesInZip)
                {
                    manifest.Add(new ArtifactFileEntry(entry.FullName, Path.GetExtension(entry.Name),
                        (int)entry.Length, 0, true, "max_files_reached"));
                    continue;
                }

                var ext = Path.GetExtension(entry.Name);

                if (entry.Length > _options.MaxFileSizeBytes)
                {
                    manifest.Add(new ArtifactFileEntry(entry.FullName, ext, (int)entry.Length, 0, true, "file_too_large"));
                    continue;
                }

                if (!CodeExtensions.Contains(ext))
                {
                    manifest.Add(new ArtifactFileEntry(entry.FullName, ext, (int)entry.Length, 0, true, "unsupported_extension"));
                    continue;
                }

                string content;
                try
                {
                    using var entryStream = entry.Open();
                    using var reader = new StreamReader(entryStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                    content = reader.ReadToEnd();
                }
                catch
                {
                    manifest.Add(new ArtifactFileEntry(entry.FullName, ext, (int)entry.Length, 0, true, "unreadable"));
                    continue;
                }

                var lineCount = CountLines(content);
                var remaining = _options.MaxCodeArtifactChars - (int)totalChars;
                if (remaining <= 100)
                {
                    manifest.Add(new ArtifactFileEntry(entry.FullName, ext, (int)entry.Length, lineCount, true, "char_budget_exhausted"));
                    continue;
                }
                if (content.Length > remaining)
                {
                    content = content[..remaining] + "\n... [обрезано]";
                }

                AppendLineNumbered(sb, entry.FullName, content);
                totalChars = sb.Length;
                manifest.Add(new ArtifactFileEntry(entry.FullName, ext, (int)entry.Length, lineCount, false, null));
            }
        }

        if (sb.Length == 0)
            return ("[ZIP-архив не содержит читаемых файлов кода]", manifest);

        return (sb.ToString(), manifest);
    }

    private static void AppendLineNumbered(StringBuilder sb, string path, string content)
    {
        sb.Append("=== FILE: ").Append(path).AppendLine(" ===");
        var lines = content.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            sb.Append((i + 1).ToString("D4")).Append(": ").AppendLine(lines[i].TrimEnd('\r'));
        }
        sb.AppendLine();
    }

    private static int CountLines(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        var n = 1;
        foreach (var c in s) if (c == '\n') n++;
        return n;
    }

    private static string Truncate(string s, int max)
        => s.Length <= max ? s : s[..max] + "\n[обрезано]";

    private static string SafeUtf8(byte[] bytes)
    {
        try { return Encoding.UTF8.GetString(bytes); }
        catch { return string.Empty; }
    }

    public static string ComputeSha256Hex(byte[] bytes)
    {
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string ComputeSha256Hex(string s)
        => ComputeSha256Hex(Encoding.UTF8.GetBytes(s ?? string.Empty));
}

public interface IDocxTextExtractor
{
    string Extract(byte[] bytes);
}
