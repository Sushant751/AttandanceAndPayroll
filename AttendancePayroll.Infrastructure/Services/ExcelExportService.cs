using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;

namespace AttendancePayroll.Infrastructure.Services;

/// <summary>
/// Standards-compliant OpenXML (.xlsx) workbook generator using System.IO.Compression and System.Xml.Linq.
/// Produces genuine Microsoft Excel .xlsx files without external binary dependencies.
/// </summary>
public sealed class ExcelExportService : IExcelExportService
{
    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypesNs = "http://schemas.openxmlformats.org/package/2006/content-types";

    public Task ExportAuditLogsAsync(IEnumerable<AuditLogDto> logs, string filePath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            if (File.Exists(filePath))
                File.Delete(filePath);

            var headers = new[]
            {
                "Timestamp (UTC)", "Username", "Module", "Action",
                "Entity", "Entity ID", "Description", "Machine Name",
                "Old Values", "New Values"
            };

            var rows = new List<string[]> { headers };
            foreach (var log in logs)
            {
                ct.ThrowIfCancellationRequested();
                rows.Add(
                [
                    log.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm:ss"),
                    log.Username,
                    log.Module,
                    log.Action,
                    log.EntityName,
                    log.EntityId ?? string.Empty,
                    log.Description,
                    log.MachineName,
                    log.OldValues ?? string.Empty,
                    log.NewValues ?? string.Empty
                ]);
            }

            using var archive = ZipFile.Open(filePath, ZipArchiveMode.Create);
            WriteXmlEntry(archive, "[Content_Types].xml", BuildContentTypes());
            WriteXmlEntry(archive, "_rels/.rels", BuildRootRels());
            WriteXmlEntry(archive, "xl/workbook.xml", BuildWorkbook("Audit Logs"));
            WriteXmlEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRels());
            WriteXmlEntry(archive, "xl/styles.xml", BuildStyles());
            WriteXmlEntry(archive, "xl/worksheets/sheet1.xml", BuildWorksheet(rows));
        }, ct);
    }

    private static void WriteXmlEntry(ZipArchive archive, string entryPath, XDocument doc)
    {
        var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        doc.Save(writer);
    }

    private static XDocument BuildContentTypes() =>
        new(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(ContentTypesNs + "Types",
                new XElement(ContentTypesNs + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(ContentTypesNs + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(ContentTypesNs + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(ContentTypesNs + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")),
                new XElement(ContentTypesNs + "Override", new XAttribute("PartName", "/xl/styles.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"))));

    private static XDocument BuildRootRels() =>
        new(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(PkgRelNs + "Relationships",
                new XElement(PkgRelNs + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                    new XAttribute("Target", "xl/workbook.xml"))));

    private static XDocument BuildWorkbook(string sheetName) =>
        new(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", RelNs),
                new XElement(MainNs + "sheets",
                    new XElement(MainNs + "sheet",
                        new XAttribute("name", sheetName),
                        new XAttribute("sheetId", "1"),
                        new XAttribute(RelNs + "id", "rId1")))));

    private static XDocument BuildWorkbookRels() =>
        new(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(PkgRelNs + "Relationships",
                new XElement(PkgRelNs + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                    new XAttribute("Target", "worksheets/sheet1.xml")),
                new XElement(PkgRelNs + "Relationship",
                    new XAttribute("Id", "rId2"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"),
                    new XAttribute("Target", "styles.xml"))));

    private static XDocument BuildStyles() =>
        new(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "styleSheet",
                new XElement(MainNs + "fonts", new XAttribute("count", "2"),
                    new XElement(MainNs + "font",
                        new XElement(MainNs + "sz", new XAttribute("val", "11")),
                        new XElement(MainNs + "name", new XAttribute("val", "Segoe UI"))),
                    new XElement(MainNs + "font",
                        new XElement(MainNs + "b"),
                        new XElement(MainNs + "color", new XAttribute("rgb", "FFFFFFFF")),
                        new XElement(MainNs + "sz", new XAttribute("val", "11")),
                        new XElement(MainNs + "name", new XAttribute("val", "Segoe UI")))),
                new XElement(MainNs + "fills", new XAttribute("count", "3"),
                    new XElement(MainNs + "fill", new XElement(MainNs + "patternFill", new XAttribute("patternType", "none"))),
                    new XElement(MainNs + "fill", new XElement(MainNs + "patternFill", new XAttribute("patternType", "gray125"))),
                    new XElement(MainNs + "fill",
                        new XElement(MainNs + "patternFill", new XAttribute("patternType", "solid"),
                            new XElement(MainNs + "fgColor", new XAttribute("rgb", "FF005FB8"))))),
                new XElement(MainNs + "borders", new XAttribute("count", "1"),
                    new XElement(MainNs + "border")),
                new XElement(MainNs + "cellXfs", new XAttribute("count", "2"),
                    new XElement(MainNs + "xf", new XAttribute("fontId", "0"), new XAttribute("fillId", "0"), new XAttribute("borderId", "0")),
                    new XElement(MainNs + "xf", new XAttribute("fontId", "1"), new XAttribute("fillId", "2"), new XAttribute("borderId", "0"), new XAttribute("applyFont", "1"), new XAttribute("applyFill", "1")))));

    private static XDocument BuildWorksheet(List<string[]> rows)
    {
        var sheetData = new XElement(MainNs + "sheetData");
        for (var r = 0; r < rows.Count; r++)
        {
            var rowEl = new XElement(MainNs + "row", new XAttribute("r", r + 1));
            var cells = rows[r];
            for (var c = 0; c < cells.Length; c++)
            {
                var cellRef = $"{GetColumnName(c)}{r + 1}";
                var cleanText = SanitizeXmlString(cells[c]);
                var cellEl = new XElement(MainNs + "c",
                    new XAttribute("r", cellRef),
                    new XAttribute("t", "inlineStr"),
                    new XAttribute("s", r == 0 ? "1" : "0"),
                    new XElement(MainNs + "is",
                        new XElement(MainNs + "t", cleanText)));
                rowEl.Add(cellEl);
            }
            sheetData.Add(rowEl);
        }

        return new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "worksheet", sheetData));
    }

    private static string GetColumnName(int columnIndex)
    {
        var sb = new StringBuilder();
        var index = columnIndex + 1;
        while (index > 0)
        {
            var rem = (index - 1) % 26;
            sb.Insert(0, (char)('A' + rem));
            index = (index - 1) / 26;
        }
        return sb.ToString();
    }

    private static string SanitizeXmlString(string? input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch == 0x9 || ch == 0xA || ch == 0xD || (ch >= 0x20 && ch <= 0xD7FF) || (ch >= 0xE000 && ch <= 0xFFFD))
                sb.Append(ch);
        }
        return sb.ToString();
    }
}
