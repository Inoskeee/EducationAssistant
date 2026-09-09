using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using EducationAssistant.Application.Labs.Pipeline;

namespace EducationAssistant.InternalApi.AI;

public sealed class OpenAiDocxTextExtractor : IDocxTextExtractor
{
    public string Extract(byte[] bytes)
    {
        if (bytes.Length == 0) return string.Empty;
        try
        {
            using var stream = new MemoryStream(bytes);
            using var doc = WordprocessingDocument.Open(stream, isEditable: false);
            var body = doc.MainDocumentPart?.Document?.Body;
            if (body is null) return string.Empty;

            var sb = new StringBuilder();
            foreach (var para in body.Descendants<Paragraph>())
            {
                var text = para.InnerText;
                if (!string.IsNullOrWhiteSpace(text))
                    sb.AppendLine(text);
            }
            return sb.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }
}
