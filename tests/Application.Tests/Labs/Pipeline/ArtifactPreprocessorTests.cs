using System.IO.Compression;
using System.Text;
using EducationAssistant.Application.Labs.Pipeline;
using EducationAssistant.Domain.Labs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EducationAssistant.Application.Tests.Labs.Pipeline;

public sealed class ArtifactPreprocessorTests
{
    private static readonly LabAnalysisPipelineOptions Options = new();
    private static readonly NullDocxExtractor Docx = new();

    private static byte[] BuildZip(params (string path, string content)[] files)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in files)
            {
                var entry = archive.CreateEntry(path);
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                writer.Write(content);
            }
        }
        return ms.ToArray();
    }

    private static ArtifactPreprocessor MakePreprocessor()
        => new(Options, Docx, NullLogger<ArtifactPreprocessor>.Instance);

    [Fact]
    public void Preprocess_Zip_FilesSortedStably_ProducesDeterministicHash()
    {
        var p = MakePreprocessor();
        var bytesA = BuildZip(("b/file2.cs", "var b = 2;\n"), ("a/file1.cs", "var a = 1;\n"));
        var bytesB = BuildZip(("a/file1.cs", "var a = 1;\n"), ("b/file2.cs", "var b = 2;\n"));

        var artifactA = p.Preprocess(bytesA, ArtifactPreprocessor.MediaTypeZip, LabComponentType.Code);
        var artifactB = p.Preprocess(bytesB, ArtifactPreprocessor.MediaTypeZip, LabComponentType.Code);

        Assert.Equal(artifactA.NormalizedArtifactHash, artifactB.NormalizedArtifactHash);

        // a/ comes before b/ in stable order, both runs.
        Assert.NotNull(artifactA.CodeText);
        var idxA = artifactA.CodeText!.IndexOf("FILE: a/file1.cs", StringComparison.Ordinal);
        var idxB = artifactA.CodeText!.IndexOf("FILE: b/file2.cs", StringComparison.Ordinal);
        Assert.True(idxA >= 0 && idxA < idxB);
    }

    [Fact]
    public void Preprocess_Zip_AddsLineNumbers()
    {
        var p = MakePreprocessor();
        var bytes = BuildZip(("Program.cs", "using System;\nConsole.WriteLine(\"hi\");\n"));

        var artifact = p.Preprocess(bytes, ArtifactPreprocessor.MediaTypeZip, LabComponentType.Code);

        Assert.NotNull(artifact.CodeText);
        Assert.Contains("0001: using System;", artifact.CodeText);
        Assert.Contains("0002: Console.WriteLine(\"hi\");", artifact.CodeText);
    }

    [Fact]
    public void Preprocess_Zip_OversizedFiles_AreSkippedDeterministically()
    {
        var opts = new LabAnalysisPipelineOptions { MaxFileSizeBytes = 100, MaxCodeArtifactChars = 10_000, MaxFilesInZip = 60 };
        var preprocessor = new ArtifactPreprocessor(opts, Docx, NullLogger<ArtifactPreprocessor>.Instance);
        var huge = new string('x', 500);
        var bytes = BuildZip(("big.cs", huge), ("ok.cs", "ok\n"));

        var artifact = preprocessor.Preprocess(bytes, ArtifactPreprocessor.MediaTypeZip, LabComponentType.Code);

        Assert.Contains(artifact.Manifest, m => m.Path == "big.cs" && m.Skipped && m.SkipReason == "file_too_large");
        Assert.Contains(artifact.Manifest, m => m.Path == "ok.cs" && !m.Skipped);
    }

    [Fact]
    public void Preprocess_ArtifactHash_ChangesWhenContentChanges()
    {
        var p = MakePreprocessor();
        var bytes1 = BuildZip(("a.cs", "v1\n"));
        var bytes2 = BuildZip(("a.cs", "v2\n"));

        var artifact1 = p.Preprocess(bytes1, ArtifactPreprocessor.MediaTypeZip, LabComponentType.Code);
        var artifact2 = p.Preprocess(bytes2, ArtifactPreprocessor.MediaTypeZip, LabComponentType.Code);

        Assert.NotEqual(artifact1.NormalizedArtifactHash, artifact2.NormalizedArtifactHash);
    }

    [Fact]
    public void Preprocess_Pdf_KeepsBinaryAndDoesNotExtractText()
    {
        var p = MakePreprocessor();
        var bytes = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D };

        var artifact = p.Preprocess(bytes, ArtifactPreprocessor.MediaTypePdf, LabComponentType.Report);

        Assert.True(artifact.IsBinaryPdf);
        Assert.Equal(bytes, artifact.PdfBytes);
        Assert.Null(artifact.CodeText);
        Assert.Null(artifact.ReportText);
    }

    private sealed class NullDocxExtractor : IDocxTextExtractor
    {
        public string Extract(byte[] bytes) => string.Empty;
    }
}
