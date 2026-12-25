using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Zelar.Tests;

/// <summary>
/// O texto de um PDF do QuestPDF, para os testes: cada fonte traz a tabela que leva o código do glifo ao
/// caractere. Sem dependência nova, e só para este formato.
/// </summary>
public static partial class PdfText
{
    public static string Of(byte[] pdf)
    {
        var raw = Encoding.Latin1.GetString(pdf);
        var objects = Objects().Matches(raw)
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
        var fonts = objects.Values
            .SelectMany(body => FontResource().Matches(body))
            .Select(match => (Name: match.Groups[1].Value, Body: objects.GetValueOrDefault(match.Groups[2].Value)))
            .Where(font => font.Body is not null && ToUnicode().IsMatch(font.Body))
            .DistinctBy(font => font.Name)
            .ToDictionary(
                font => font.Name, font => Map(Inflate(objects[ToUnicode().Match(font.Body!).Groups[1].Value])));
        var text = new StringBuilder();
        foreach (var content in objects.Values.Where(body => body.Contains("FlateDecode")).Select(Inflate))
        {
            var font = new Dictionary<int, string>();
            foreach (Match token in ContentToken().Matches(content.Contains("BT") ? content : ""))
            {
                if (token.Groups[1].Success)
                {
                    font = fonts[token.Groups[1].Value];
                }
                else if (token.Groups[2].Success)
                {
                    foreach (var glyph in token.Groups[2].Value.Chunk(4))
                    {
                        text.Append(font.GetValueOrDefault(Convert.ToInt32(new string(glyph), 16)));
                    }
                }
                else
                {
                    text.Append('\n');
                }
            }
        }

        return text.ToString();
    }

    private static string Inflate(string body)
    {
        var start = body.IndexOf("stream", StringComparison.Ordinal) + "stream".Length;
        var data = body[start..body.LastIndexOf("endstream", StringComparison.Ordinal)].TrimStart('\r', '\n');
        using var zip = new ZLibStream(new MemoryStream(Encoding.Latin1.GetBytes(data)), CompressionMode.Decompress);
        using var reader = new StreamReader(zip, Encoding.Latin1);
        return reader.ReadToEnd();
    }

    private static Dictionary<int, string> Map(string cmap)
    {
        static int Hex(Group group) => Convert.ToInt32(group.Value, 16);
        var map = new Dictionary<int, string>();
        foreach (Match section in CharSection().Matches(cmap))
        {
            foreach (Match entry in CharEntry().Matches(section.Groups[1].Value))
            {
                map[Hex(entry.Groups[1])] = char.ConvertFromUtf32(Hex(entry.Groups[2]));
            }
        }

        foreach (Match section in RangeSection().Matches(cmap))
        {
            foreach (Match entry in RangeEntry().Matches(section.Groups[1].Value))
            {
                for (var glyph = Hex(entry.Groups[1]); glyph <= Hex(entry.Groups[2]); glyph++)
                {
                    map[glyph] = char.ConvertFromUtf32(Hex(entry.Groups[3]) + glyph - Hex(entry.Groups[1]));
                }
            }
        }

        return map;
    }

    [GeneratedRegex(@"(\d+) 0 obj\b(.*?)endobj", RegexOptions.Singleline)]
    private static partial Regex Objects();

    [GeneratedRegex(@"/(F\d+) (\d+) 0 R")]
    private static partial Regex FontResource();

    [GeneratedRegex(@"/ToUnicode (\d+) 0 R")]
    private static partial Regex ToUnicode();

    [GeneratedRegex(@"/(F\d+) [\d.]+ Tf|<([0-9A-F]+)>|\bET\b")]
    private static partial Regex ContentToken();

    [GeneratedRegex("beginbfchar(.*?)endbfchar", RegexOptions.Singleline)]
    private static partial Regex CharSection();

    [GeneratedRegex("<([0-9A-F]+)> <([0-9A-F]+)>")]
    private static partial Regex CharEntry();

    [GeneratedRegex("beginbfrange(.*?)endbfrange", RegexOptions.Singleline)]
    private static partial Regex RangeSection();

    [GeneratedRegex("<([0-9A-F]+)> <([0-9A-F]+)> <([0-9A-F]+)>")]
    private static partial Regex RangeEntry();
}
