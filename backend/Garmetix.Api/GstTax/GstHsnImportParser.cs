using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Garmetix.Api.GstTax;

public sealed record GstImportRow(int LineNumber, IReadOnlyDictionary<string, string> Values);

public sealed record GstImportSheet(IReadOnlyList<string> Headers, IReadOnlyList<GstImportRow> Rows);

/// <summary>
/// Reads an HSN/SAC upload (CSV, or the first worksheet of an .xlsx workbook) into named values. Excel needs two
/// corrections: it stores a typed HSN code as a number, dropping a leading zero ("0406" becomes 406), and it stores
/// a percent-formatted rate as a fraction ("5%" becomes 0.05).
/// </summary>
public static class GstHsnImportParser
{
    private const long MaxPartBytes = 40 * 1024 * 1024;
    private const int MaxRows = 100_000;

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelationshipAttribute = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationship = "http://schemas.openxmlformats.org/package/2006/relationships";

    private static readonly HashSet<string> CodeColumns = new(StringComparer.OrdinalIgnoreCase) { "HsnCode", "ChapterCode" };

    private readonly record struct Cell(string Text, bool IsNumber);

    /// <summary>An .xlsx file is a zip package, so its first bytes tell the two formats apart whatever the name says.</summary>
    public static bool LooksLikeXlsx(ReadOnlySpan<byte> firstBytes) => firstBytes.Length >= 2 && firstBytes[0] == 'P' && firstBytes[1] == 'K';

    /// <exception cref="InvalidDataException">The file cannot be read.</exception>
    public static GstImportSheet Parse(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();
        buffer.Position = 0;

        try
        {
            return LooksLikeXlsx(bytes) ? FromRows(ReadXlsx(buffer)) : FromRows(ReadCsv(buffer));
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException("The Excel file is damaged and could not be read.", ex);
        }
    }

    private static GstImportSheet FromRows(IEnumerable<(int LineNumber, IReadOnlyList<Cell> Cells)> rows)
    {
        string[]? headers = null;
        var result = new List<GstImportRow>();
        foreach (var (lineNumber, cells) in rows)
        {
            if (cells.All(c => string.IsNullOrWhiteSpace(c.Text)))
            {
                continue;
            }

            if (headers is null)
            {
                headers = cells.Select(c => c.Text.Trim()).ToArray();
                continue;
            }

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Length && i < cells.Count; i++)
            {
                var text = cells[i].Text.Trim();
                // Codes are 2, 4, 6 or 8 digits and only chapters 01-09 start with zero, so an odd length means
                // exactly one zero was dropped.
                if (cells[i].IsNumber && CodeColumns.Contains(headers[i]) && text.Length % 2 == 1 && text.All(char.IsAsciiDigit))
                {
                    text = "0" + text;
                }

                values[headers[i]] = text;
            }

            result.Add(new GstImportRow(lineNumber, values));
        }

        return headers is null
            ? throw new InvalidDataException("The file is empty.")
            : new GstImportSheet(headers, result);
    }

    private static IEnumerable<(int, IReadOnlyList<Cell>)> ReadCsv(Stream stream)
    {
        using var reader = new StreamReader(stream);
        var lineNumber = 0;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            CheckRowLimit(lineNumber);
            yield return (lineNumber, SplitCsvLine(line));
        }
    }

    private static List<Cell> SplitCsvLine(string line)
    {
        var values = new List<Cell>();
        var current = new StringBuilder();
        var inQuotes = false;
        for (var index = 0; index < line.Length; index++)
        {
            var ch = line[index];
            if (ch == '"')
            {
                if (inQuotes && index + 1 < line.Length && line[index + 1] == '"')
                {
                    current.Append('"');
                    index++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == ',' && !inQuotes)
            {
                values.Add(new Cell(current.ToString(), false));
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        values.Add(new Cell(current.ToString(), false));
        return values;
    }

    private static List<(int, IReadOnlyList<Cell>)> ReadXlsx(Stream stream)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var workbook = LoadPart(archive, "xl/workbook.xml") ?? throw new InvalidDataException("This is not an Excel (.xlsx) workbook.");
        var relationships = LoadPart(archive, "xl/_rels/workbook.xml.rels") ?? throw new InvalidDataException("This is not an Excel (.xlsx) workbook.");

        var firstSheetId = workbook.Descendants(Main + "sheet").FirstOrDefault()?.Attribute(RelationshipAttribute + "id")?.Value;
        var target = relationships.Root?.Elements(PackageRelationship + "Relationship")
            .FirstOrDefault(r => r.Attribute("Id")?.Value == firstSheetId)?.Attribute("Target")?.Value
            ?? throw new InvalidDataException("The workbook has no worksheet.");
        var sheet = LoadPart(archive, target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target)
            ?? throw new InvalidDataException("The workbook's first worksheet is missing.");

        var sharedStrings = LoadPart(archive, "xl/sharedStrings.xml")?.Root?.Elements(Main + "si")
            .Select(ReadText)
            .ToList() ?? [];
        var percentStyles = ReadPercentStyles(LoadPart(archive, "xl/styles.xml"));

        var rows = new List<(int, IReadOnlyList<Cell>)>();
        var previousRow = 0;
        foreach (var row in sheet.Descendants(Main + "row"))
        {
            var rowNumber = int.TryParse(row.Attribute("r")?.Value, out var declared) ? declared : previousRow + 1;
            previousRow = rowNumber;
            CheckRowLimit(rows.Count + 1);

            var cells = new SortedDictionary<int, Cell>();
            var nextColumn = 0;
            foreach (var element in row.Elements(Main + "c"))
            {
                var reference = element.Attribute("r")?.Value;
                var column = reference is null ? nextColumn : ColumnIndex(reference);
                if (column is < 0 or > 255)
                {
                    continue;
                }

                nextColumn = column + 1;
                cells[column] = ReadCell(element, sharedStrings, percentStyles);
            }

            var width = cells.Count == 0 ? 0 : cells.Keys.Max() + 1;
            rows.Add((rowNumber, Enumerable.Range(0, width).Select(i => cells.TryGetValue(i, out var cell) ? cell : new Cell(string.Empty, false)).ToList()));
        }

        return rows;
    }

    private static Cell ReadCell(XElement element, IReadOnlyList<string> sharedStrings, IReadOnlySet<int> percentStyles)
    {
        var type = element.Attribute("t")?.Value;
        var raw = element.Element(Main + "v")?.Value ?? string.Empty;
        switch (type)
        {
            case "s":
                return new Cell(int.TryParse(raw, out var index) && index >= 0 && index < sharedStrings.Count ? sharedStrings[index] : string.Empty, false);
            case "inlineStr":
                var inline = element.Element(Main + "is");
                return new Cell(inline is null ? string.Empty : ReadText(inline), false);
            case "b":
                return new Cell(raw == "1" ? "true" : "false", false);
            case "str":
                return new Cell(raw, false);
            case "e":
                return new Cell(string.Empty, false);
        }

        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number) || Math.Abs(number) > 1e15)
        {
            return new Cell(raw, false);
        }

        var value = Math.Round((decimal)number, 10);
        if (int.TryParse(element.Attribute("s")?.Value, out var style) && percentStyles.Contains(style))
        {
            value *= 100m;
        }

        return new Cell(value.ToString("0.##########", CultureInfo.InvariantCulture), true);
    }

    // Phonetic-guide runs (rPh) are not part of the cell's text.
    private static string ReadText(XElement container)
        => string.Concat(container.Descendants(Main + "t").Where(t => t.Parent?.Name != Main + "rPh").Select(t => t.Value));

    private static HashSet<int> ReadPercentStyles(XDocument? styles)
    {
        var result = new HashSet<int>();
        if (styles?.Root is null)
        {
            return result;
        }

        // Built-in formats 9 and 10 are "0%" and "0.00%"; custom ones are percentages when they contain "%".
        var percentFormats = new HashSet<int> { 9, 10 };
        foreach (var format in styles.Root.Elements(Main + "numFmts").Elements(Main + "numFmt"))
        {
            if (int.TryParse(format.Attribute("numFmtId")?.Value, out var id) && (format.Attribute("formatCode")?.Value.Contains('%') ?? false))
            {
                percentFormats.Add(id);
            }
        }

        var index = 0;
        foreach (var style in styles.Root.Elements(Main + "cellXfs").Elements(Main + "xf"))
        {
            if (int.TryParse(style.Attribute("numFmtId")?.Value, out var id) && percentFormats.Contains(id))
            {
                result.Add(index);
            }

            index++;
        }

        return result;
    }

    private static XDocument? LoadPart(ZipArchive archive, string path)
    {
        var entry = archive.GetEntry(path);
        if (entry is null)
        {
            return null;
        }

        if (entry.Length > MaxPartBytes)
        {
            throw new InvalidDataException("The Excel file is too large to import. Split it into smaller files.");
        }

        using var part = entry.Open();
        return XDocument.Load(part);
    }

    private static int ColumnIndex(string cellReference)
    {
        var total = 0;
        foreach (var letter in cellReference.TakeWhile(char.IsAsciiLetter).Take(4))
        {
            total = (total * 26) + (char.ToUpperInvariant(letter) - 'A' + 1);
        }

        return total - 1;
    }

    private static void CheckRowLimit(int rows)
    {
        if (rows > MaxRows)
        {
            throw new InvalidDataException($"The file has more than {MaxRows:N0} rows. Split it into smaller files.");
        }
    }
}
