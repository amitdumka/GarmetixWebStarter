using System.IO.Compression;
using System.Text;
using Garmetix.Api.GstReturns;
using Garmetix.Api.GstTax;
using Xunit;

namespace Garmetix.Api.Tests.GstTax;

public sealed class GstHsnImportParserTests
{
    [Fact]
    public void Csv_ReadsQuotedValuesAndKeepsFileLineNumbers()
    {
        var sheet = Parse("HsnCode,Description,DefaultGstRate\n\n6203,\"Suits, \"\"formal\"\"\",5\n");

        var row = Assert.Single(sheet.Rows);
        Assert.Equal(3, row.LineNumber);
        Assert.Equal("Suits, \"formal\"", row.Values["Description"]);
        Assert.Equal("5", row.Values["defaultgstrate"]);
    }

    [Fact]
    public void Xlsx_ReadsTheDownloadableTemplateShape()
    {
        var bytes = SimpleXlsxBuilder.Build([new XlsxSheet("HSN", ["HsnCode", "Description"], [["0406", "Cheese & curd"]])]);

        var row = Assert.Single(GstHsnImportParser.Parse(new MemoryStream(bytes)).Rows);

        Assert.Equal("0406", row.Values["HsnCode"]);
        Assert.Equal("Cheese & curd", row.Values["Description"]);
    }

    [Fact]
    public void Xlsx_AsExcelSavesIt_RestoresLeadingZeroAndPercentRates()
    {
        // Shared strings, numeric codes, a blank column gap and a percent-styled cell (style 1 = format 9, "0%").
        var workbook = Workbook(
            sharedStrings: ["HsnCode", "ChapterCode", "Description", "DefaultGstRate", "CessRate", "Cheese"],
            sheetRows:
            """
            <row r="1"><c r="A1" t="s"><v>0</v></c><c r="B1" t="s"><v>1</v></c><c r="C1" t="s"><v>2</v></c><c r="D1" t="s"><v>3</v></c><c r="E1" t="s"><v>4</v></c></row>
            <row r="3"><c r="A3"><v>406</v></c><c r="B3"><v>4</v></c><c r="C3" t="s"><v>5</v></c><c r="D3" s="1"><v>0.05</v></c></row>
            <row r="4"><c r="A4"><v>4061000</v></c><c r="D4"><v>0.25</v></c><c r="E4"><v>1.2000000000000002</v></c></row>
            <row r="5"><c r="A5"><v>62</v></c></row>
            """);

        var rows = GstHsnImportParser.Parse(workbook).Rows;

        Assert.Equal(3, rows.Count);
        Assert.Equal(3, rows[0].LineNumber);
        Assert.Equal("0406", rows[0].Values["HsnCode"]);
        Assert.Equal("04", rows[0].Values["ChapterCode"]);
        Assert.Equal("Cheese", rows[0].Values["Description"]);
        Assert.Equal("5", rows[0].Values["DefaultGstRate"]);
        Assert.Equal("04061000", rows[1].Values["HsnCode"]);
        // A plain number is a real rate (0.25% exists) and must not be multiplied.
        Assert.Equal("0.25", rows[1].Values["DefaultGstRate"]);
        Assert.Equal("1.2", rows[1].Values["CessRate"]);
        Assert.Equal("62", rows[2].Values["HsnCode"]);
    }

    [Fact]
    public void Csv_DoesNotPadATypedCode()
    {
        Assert.Equal("406", Parse("HsnCode\n406\n").Rows[0].Values["HsnCode"]);
    }

    [Fact]
    public void EmptyFile_IsRejected()
    {
        Assert.Throws<InvalidDataException>(() => Parse(""));
    }

    [Fact]
    public void ZipThatIsNotAWorkbook_IsRejected()
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            zip.CreateEntry("readme.txt");
        }

        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => GstHsnImportParser.Parse(stream));
    }

    private static GstImportSheet Parse(string csv) => GstHsnImportParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes(csv)));

    private static MemoryStream Workbook(string[] sharedStrings, string sheetRows)
    {
        const string main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "xl/workbook.xml", $"<workbook xmlns=\"{main}\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Rates\" sheetId=\"1\" r:id=\"rId7\"/></sheets></workbook>");
            Add(zip, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId7\" Target=\"worksheets/data.xml\"/></Relationships>");
            Add(zip, "xl/sharedStrings.xml", $"<sst xmlns=\"{main}\">{string.Concat(sharedStrings.Select(s => $"<si><t>{s}</t></si>"))}</sst>");
            Add(zip, "xl/styles.xml", $"<styleSheet xmlns=\"{main}\"><cellXfs><xf numFmtId=\"0\"/><xf numFmtId=\"9\"/></cellXfs></styleSheet>");
            Add(zip, "xl/worksheets/data.xml", $"<worksheet xmlns=\"{main}\"><sheetData>{sheetRows}</sheetData></worksheet>");
        }

        stream.Position = 0;
        return stream;
    }

    private static void Add(ZipArchive zip, string path, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
