using System.IO.Compression;
using System.Net;
using System.Xml.Linq;

namespace Fms.Api.Tests;

internal sealed record ExportWorkbook(string[][] Rows, XDocument Sheet)
{
    internal static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    internal static async Task<ExportWorkbook> OpenAsync(HttpClient browser, string path, string file, string name, int columns)
    {
        using var answer = await browser.GetAsync(path, Cancel);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("attachment", answer.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(file, answer.Content.Headers.ContentDisposition.FileNameStar);
        Assert.True(answer.Headers.CacheControl!.NoStore);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", answer.Content.Headers.ContentType!.MediaType);
        using var content = new MemoryStream(await answer.Content.ReadAsByteArrayAsync(Cancel));
        using var archive = new ZipArchive(content, ZipArchiveMode.Read);
        Assert.Equal(6, archive.Entries.Count);
        Assert.Equal("Types", Read(archive, "[Content_Types].xml").Root!.Name.LocalName);
        Assert.Equal("Relationships", Read(archive, "_rels/.rels").Root!.Name.LocalName);
        Assert.Equal(2, Read(archive, "xl/_rels/workbook.xml.rels").Root!.Elements().Count());
        Assert.Equal(name, (string?)Read(archive, "xl/workbook.xml").Descendants(Spreadsheet + "sheet").Single().Attribute("name"));
        var styles = Read(archive, "xl/styles.xml");
        Assert.NotNull(styles.Descendants(Spreadsheet + "b").Single());
        Assert.Equal("dd/mm/yyyy", (string?)styles.Descendants(Spreadsheet + "numFmt").Single().Attribute("formatCode"));
        var sheet = Read(archive, "xl/worksheets/sheet1.xml");
        Assert.Equal("frozen", (string?)sheet.Descendants(Spreadsheet + "pane").Single().Attribute("state"));
        Assert.Empty(sheet.Descendants(Spreadsheet + "f"));
        var rows = sheet.Descendants(Spreadsheet + "row").Select(row => ReadRow(row, columns)).ToArray();
        return new(rows, sheet);
    }

    private static string[] ReadRow(XElement row, int columns)
    {
        var values = Enumerable.Repeat("", columns).ToArray();
        foreach (var cell in row.Elements(Spreadsheet + "c"))
        {
            var column = ((string)cell.Attribute("r")!)[0] - 'A';
            values[column] = cell.Descendants(Spreadsheet + "t").SingleOrDefault()?.Value ??
                cell.Element(Spreadsheet + "v")?.Value ?? "";
        }
        return values;
    }

    private static XDocument Read(ZipArchive archive, string path)
    {
        using var part = archive.GetEntry(path)!.Open();
        return XDocument.Load(part, LoadOptions.PreserveWhitespace);
    }
}
