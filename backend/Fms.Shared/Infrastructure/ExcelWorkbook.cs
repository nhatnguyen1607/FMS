using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Fms.Shared.Infrastructure;

internal static partial class ExcelWorkbook
{
    private const string Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    internal static byte[] Write(string sheet, string[] headers, object?[][] rows)
    {
        using var content = new MemoryStream();
        using (var archive = new ZipArchive(content, ZipArchiveMode.Create, leaveOpen: true))
        {
            WritePart(archive, "[Content_Types].xml", ContentTypes);
            WritePart(archive, "_rels/.rels", RootRelationships);
            WritePart(archive, "xl/_rels/workbook.xml.rels", WorkbookRelationships);
            WritePart(archive, "xl/styles.xml", Styles);

            using (var workbook = OpenPart(archive, "xl/workbook.xml"))
            {
                workbook.WriteStartElement("workbook", Spreadsheet);
                workbook.WriteStartElement("bookViews", Spreadsheet);
                workbook.WriteElementString("workbookView", Spreadsheet, "");
                workbook.WriteEndElement();
                workbook.WriteStartElement("sheets", Spreadsheet);
                workbook.WriteStartElement("sheet", Spreadsheet);
                workbook.WriteAttributeString("name", sheet);
                workbook.WriteAttributeString("sheetId", "1");
                workbook.WriteAttributeString("r", "id", Relationships, "rId1");
                workbook.WriteEndElement();
                workbook.WriteEndElement();
                workbook.WriteEndElement();
            }

            using var worksheet = OpenPart(archive, "xl/worksheets/sheet1.xml");
            WriteSheet(worksheet, headers, rows);
        }
        return content.ToArray();
    }

    private static void WriteSheet(XmlWriter xml, string[] headers, object?[][] rows)
    {
        xml.WriteStartElement("worksheet", Spreadsheet);
        xml.WriteRaw("""
            <sheetViews><sheetView workbookViewId="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews>
            """);
        xml.WriteStartElement("cols", Spreadsheet);
        for (var index = 0; index < headers.Length; index++)
        {
            var width = headers[index].Length;
            foreach (var row in rows) width = Math.Max(width, DisplayWidth(row[index]));
            var column = (index + 1).ToString(CultureInfo.InvariantCulture);
            xml.WriteStartElement("col", Spreadsheet);
            xml.WriteAttributeString("min", column);
            xml.WriteAttributeString("max", column);
            xml.WriteAttributeString("width", Math.Clamp(width + 2, 10, 60).ToString(CultureInfo.InvariantCulture));
            xml.WriteAttributeString("customWidth", "1");
            xml.WriteEndElement();
        }
        xml.WriteEndElement();

        xml.WriteStartElement("sheetData", Spreadsheet);
        WriteRow(xml, 1, headers, header: true);
        for (var index = 0; index < rows.Length; index++) WriteRow(xml, index + 2, rows[index], header: false);
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static int DisplayWidth(object? value) => value switch
    {
        string text => text.Split('\n').Max(line => line.Length),
        DateOnly => 10,
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture).Length,
        _ => 0,
    };

    private static string ColumnName(int index)
    {
        var letter = (char)('A' + index % 26);
        return index < 26 ? letter.ToString() : ColumnName(index / 26 - 1) + letter;
    }

    private static void WriteRow(XmlWriter xml, int number, object?[] cells, bool header)
    {
        xml.WriteStartElement("row", Spreadsheet);
        var row = number.ToString(CultureInfo.InvariantCulture);
        xml.WriteAttributeString("r", row);
        for (var index = 0; index < cells.Length; index++)
        {
            var value = cells[index];
            if (value is null) continue;
            xml.WriteStartElement("c", Spreadsheet);
            xml.WriteAttributeString("r", $"{ColumnName(index)}{row}");
            if (header) xml.WriteAttributeString("s", "1");
            switch (value)
            {
                case string text:
                    xml.WriteAttributeString("t", "inlineStr");
                    xml.WriteStartElement("is", Spreadsheet);
                    xml.WriteStartElement("t", Spreadsheet);
                    xml.WriteAttributeString("xml", "space", null, "preserve");
                    xml.WriteString(CleanText(text));
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                    break;
                case DateOnly date:
                    xml.WriteAttributeString("s", "2");
                    var serial = date.DayNumber - new DateOnly(1899, 12, 31).DayNumber;
                    if (date >= new DateOnly(1900, 3, 1)) serial++;
                    xml.WriteElementString("v", Spreadsheet, serial.ToString(CultureInfo.InvariantCulture));
                    break;
                case IFormattable numberValue:
                    xml.WriteElementString("v", Spreadsheet, numberValue.ToString(null, CultureInfo.InvariantCulture));
                    break;
            }
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }

    private static string CleanText(string value)
    {
        var text = new StringBuilder(Math.Min(value.Length, 32767));
        foreach (var rune in value.EnumerateRunes())
        {
            if (rune.IsBmp && !XmlConvert.IsXmlChar((char)rune.Value)) continue;
            if (text.Length + rune.Utf16SequenceLength > 32767) break;
            text.Append(rune.ToString());
        }
        return ExcelEscape().Replace(text.ToString(), "_x005F_$1");
    }

    [GeneratedRegex("_(x[0-9a-fA-F]{4}_)", RegexOptions.CultureInvariant)]
    private static partial Regex ExcelEscape();

    private static XmlWriter OpenPart(ZipArchive archive, string name) =>
        XmlWriter.Create(archive.CreateEntry(name).Open(), new XmlWriterSettings
        {
            CloseOutput = true,
            NewLineHandling = NewLineHandling.Entitize,
        });

    private static void WritePart(ZipArchive archive, string name, string content)
    {
        using var writer = OpenPart(archive, name);
        writer.WriteRaw(content);
    }

    private const string ContentTypes = """
        <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
          <Default Extension="xml" ContentType="application/xml"/>
          <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
          <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
          <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
        </Types>
        """;

    private const string RootRelationships = """
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
        </Relationships>
        """;

    private const string WorkbookRelationships = """
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
          <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
        </Relationships>
        """;

    private const string Styles = """
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <numFmts count="1"><numFmt numFmtId="164" formatCode="dd/mm/yyyy"/></numFmts>
          <fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>
          <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills>
          <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
          <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
          <cellXfs count="3">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
            <xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/>
            <xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
          </cellXfs>
          <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
        </styleSheet>
        """;
}
