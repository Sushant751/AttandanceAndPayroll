using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Services;

/// <summary>
/// Generates Payslips, pure C# PDF 1.4 documents (Payslips & Reports), and OpenXML (.xlsx) reports.
/// </summary>
public sealed class PayslipAndReportingService : IPayslipService, IReportingService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IPermissionService _permissions;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;

    public PayslipAndReportingService(
        AttendancePayrollDbContext db,
        IPermissionService permissions,
        INotificationService notifications,
        IAuditLogService audit)
    {
        _db = db;
        _permissions = permissions;
        _notifications = notifications;
        _audit = audit;
    }

    public async Task<IReadOnlyList<PayslipDto>> GeneratePayslipsForRunAsync(Guid actingUserId, Guid payrollRunId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayslipGenerate, ct);

        var run = await _db.PayrollRuns
            .Include(r => r.Details).ThenInclude(d => d.Employee)
            .FirstOrDefaultAsync(r => r.PayrollRunId == payrollRunId, ct)
            ?? throw new EntityNotFoundException(nameof(PayrollRun), payrollRunId);

        if (run.Status != PayrollRunStatus.Approved && run.Status != PayrollRunStatus.Locked)
            throw new DomainException("Payslips can only be generated for Approved or Locked payroll runs.");

        var generated = new List<PayslipDto>();

        foreach (var detail in run.Details)
        {
            var payslipNumber = $"PS-{run.Year}{run.Month:D2}-{detail.Employee.EmployeeCode}";
            var existing = await _db.Payslips.AsNoTracking().FirstOrDefaultAsync(
                p => (p.EmployeeId == detail.EmployeeId && p.Year == run.Year && p.Month == run.Month)
                     || p.PayslipNumber == payslipNumber, ct);

            if (existing is not null)
            {
                throw new DomainException(
                    $"Duplicate payslip blocked: Payslip '{existing.PayslipNumber}' already exists for '{detail.Employee.FullName}' for {run.Year}-{run.Month:D2}. Delete the existing payslip with a remark first before regenerating.");
            }

            var created = new Payslip
            {
                PayslipId = Guid.NewGuid(),
                PayrollDetailId = detail.PayrollDetailId,
                EmployeeId = detail.EmployeeId,
                Year = run.Year,
                Month = run.Month,
                PayslipNumber = payslipNumber,
                GrossSalary = detail.GrossEarnings,
                TotalDeductions = detail.TotalDeductions,
                NetSalary = detail.NetSalary,
                AmountInWords = NumberToIndianWords(detail.NetSalary),
                GeneratedAtUtc = DateTime.UtcNow,
                GeneratedBy = actingUserId
            };
            await _db.Payslips.AddAsync(created, ct);

            await _notifications.CreateAsync(detail.Employee.UserId, NotificationCategory.Payslip,
                $"Payslip Available ({run.Year}-{run.Month:D2})",
                $"Your payslip {created.PayslipNumber} (Net Pay: {created.NetSalary:N2}) is ready to download.", ct);

            generated.Add(new PayslipDto(
                created.PayslipId, created.PayrollDetailId, created.EmployeeId,
                detail.Employee.EmployeeCode, detail.Employee.FullName,
                created.Year, created.Month, created.PayslipNumber,
                created.GrossSalary, created.TotalDeductions, created.NetSalary,
                created.AmountInWords, created.GeneratedAtUtc));
        }

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "PayslipsGenerated", ModuleCodes.Payslips,
            nameof(PayrollRun), payrollRunId.ToString(), null, new { Count = generated.Count, run.Year, run.Month },
            $"Generated {generated.Count} payslip(s) for {run.Year}-{run.Month:D2}.", ct);

        return generated;
    }

    public async Task DeletePayslipAsync(Guid actingUserId, Guid payslipId, string remark, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayslipGenerate, ct);

        if (string.IsNullOrWhiteSpace(remark) || remark.Trim().Length < 3)
            throw new ValidationException("A deletion remark (at least 3 characters) is required to delete a payslip.");

        var ps = await _db.Payslips
            .Include(p => p.Employee)
            .FirstOrDefaultAsync(p => p.PayslipId == payslipId, ct)
            ?? throw new EntityNotFoundException(nameof(Payslip), payslipId);

        var trimmedRemark = remark.Trim();
        var oldSnapshot = new
        {
            ps.PayslipId,
            ps.PayslipNumber,
            ps.Employee.EmployeeCode,
            EmployeeName = ps.Employee.FullName,
            ps.Year,
            ps.Month,
            ps.GrossSalary,
            ps.TotalDeductions,
            ps.NetSalary
        };

        _db.Payslips.Remove(ps);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "PayslipDeleted", ModuleCodes.Payslips,
            nameof(Payslip), payslipId.ToString(), oldSnapshot, new { Remark = trimmedRemark },
            $"Deleted payslip '{ps.PayslipNumber}' for '{ps.Employee.FullName}' ({ps.Year}-{ps.Month:D2}). Remark: {trimmedRemark}", ct);
    }

    public async Task<IReadOnlyList<PayslipDto>> GetPayslipsAsync(Guid actingUserId, Guid? employeeId = null, int? year = null, int? month = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayslipView, ct);

        var canViewAll = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayrollView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayslipGenerate);
        if (!canViewAll)
        {
            var myEmpId = await _db.Employees.AsNoTracking()
                .Where(e => e.UserId == actingUserId && !e.IsDeleted)
                .Select(e => (Guid?)e.EmployeeId).FirstOrDefaultAsync(ct);
            if (!myEmpId.HasValue) return Array.Empty<PayslipDto>();
            employeeId = myEmpId.Value;
        }

        var q = _db.Payslips.AsNoTracking().Include(p => p.Employee).AsQueryable();
        if (employeeId.HasValue && employeeId.Value != Guid.Empty) q = q.Where(p => p.EmployeeId == employeeId.Value);
        if (year.HasValue) q = q.Where(p => p.Year == year.Value);
        if (month.HasValue) q = q.Where(p => p.Month == month.Value);

        var rows = await q.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).Take(200).ToListAsync(ct);
        return rows.Select(p => new PayslipDto(
            p.PayslipId, p.PayrollDetailId, p.EmployeeId, p.Employee.EmployeeCode, p.Employee.FullName,
            p.Year, p.Month, p.PayslipNumber, p.GrossSalary, p.TotalDeductions, p.NetSalary,
            p.AmountInWords, p.GeneratedAtUtc)).ToList();
    }

    public async Task<PayslipDetailViewDto> GetPayslipDetailAsync(Guid actingUserId, Guid payslipId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayslipView, ct);

        var ps = await _db.Payslips.AsNoTracking()
            .Include(p => p.Employee).ThenInclude(e => e.Company)
            .Include(p => p.Employee).ThenInclude(e => e.Department)
            .Include(p => p.Employee).ThenInclude(e => e.Designation)
            .Include(p => p.PayrollDetail).ThenInclude(d => d.Earnings)
            .Include(p => p.PayrollDetail).ThenInclude(d => d.Deductions)
            .FirstOrDefaultAsync(p => p.PayslipId == payslipId, ct)
            ?? throw new EntityNotFoundException(nameof(Payslip), payslipId);

        var canViewAll = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayrollView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayslipGenerate);
        if (!canViewAll && ps.Employee.UserId != actingUserId)
            throw new UnauthorizedOperationException("You can only view your own payslips.", PermissionCodes.PayslipView);

        var detail = ps.PayrollDetail;
        var earnings = detail.Earnings
            .OrderBy(e => e.ComponentCode)
            .Select(e => new PayslipLineItemDto(e.ComponentCode, e.ComponentName, e.Amount))
            .ToList();

        var deductions = detail.Deductions
            .OrderBy(d => d.ComponentCode)
            .Select(d => new PayslipLineItemDto(d.ComponentCode, d.ComponentName, d.Amount))
            .ToList();

        if (deductions.Count == 0)
        {
            // Show explicit zero statutory summary rows so Admin sees PF/ESI/PT/TDS/Loan clearly
            deductions.Add(new PayslipLineItemDto("EPF", "Provident Fund (EPF)", detail.PfEmployee));
            deductions.Add(new PayslipLineItemDto("ESI", "Employee State Insurance (ESI)", detail.EsiEmployee));
            deductions.Add(new PayslipLineItemDto("PT", "Professional Tax (PT)", detail.ProfessionalTax));
            deductions.Add(new PayslipLineItemDto("TDS", "Income Tax (TDS)", detail.TdsAmount));
            deductions.Add(new PayslipLineItemDto("LOAN", "Loan / Advance EMI", detail.LoanDeduction));
        }

        var addrParts = new[] { ps.Employee.Company.Address, ps.Employee.Company.City, ps.Employee.Company.State, ps.Employee.Company.PinCode }
            .Where(s => !string.IsNullOrWhiteSpace(s));

        return new PayslipDetailViewDto(
            ps.PayslipId,
            ps.PayslipNumber,
            ps.Employee.Company.CompanyName,
            string.Join(", ", addrParts),
            ps.Employee.EmployeeCode,
            ps.Employee.FullName,
            ps.Employee.Department.DepartmentName,
            ps.Employee.Designation.DesignationName,
            ps.Year,
            ps.Month,
            detail.WorkingDays,
            detail.PayableDays,
            detail.UnpaidDays,
            detail.OvertimeHours,
            ps.GrossSalary,
            ps.TotalDeductions,
            ps.NetSalary,
            ps.AmountInWords,
            ps.GeneratedAtUtc,
            earnings,
            deductions);
    }

    public async Task ExportPayslipPdfAsync(Guid actingUserId, Guid payslipId, string filePath, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayslipView, ct);

        var ps = await _db.Payslips.AsNoTracking()
            .Include(p => p.Employee).ThenInclude(e => e.Company)
            .Include(p => p.Employee).ThenInclude(e => e.Department)
            .Include(p => p.Employee).ThenInclude(e => e.Designation)
            .Include(p => p.PayrollDetail).ThenInclude(d => d.Earnings)
            .Include(p => p.PayrollDetail).ThenInclude(d => d.Deductions)
            .FirstOrDefaultAsync(p => p.PayslipId == payslipId, ct)
            ?? throw new EntityNotFoundException(nameof(Payslip), payslipId);

        var canViewAll = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayrollView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayslipGenerate);
        if (!canViewAll && ps.Employee.UserId != actingUserId)
            throw new UnauthorizedOperationException("You can only download your own payslips.");

        var lines = new List<string>
        {
            ps.Employee.Company.CompanyName.ToUpperInvariant(),
            $"PAYSLIP FOR {new DateTime(ps.Year, ps.Month, 1):MMMM yyyy}   |   No: {ps.PayslipNumber}",
            new string('-', 84),
            $"Employee: {ps.Employee.FullName} ({ps.Employee.EmployeeCode})",
            $"Department: {ps.Employee.Department.DepartmentName}   |   Designation: {ps.Employee.Designation.DesignationName}",
            $"Working Days: {ps.PayrollDetail.WorkingDays:0.##}   |   Paid Days: {ps.PayrollDetail.PayableDays:0.##}   |   Unpaid Days: {ps.PayrollDetail.UnpaidDays:0.##}",
            new string('-', 84),
            "EARNINGS:"
        };

        foreach (var e in ps.PayrollDetail.Earnings)
            lines.Add($"  {e.ComponentName,-48} {e.Amount,15:N2}");

        lines.Add(new string('-', 84));
        lines.Add("DEDUCTIONS:");
        foreach (var d in ps.PayrollDetail.Deductions)
            lines.Add($"  {d.ComponentName,-48} {d.Amount,15:N2}");

        lines.Add(new string('-', 84));
        lines.Add($"  {"GROSS SALARY",-48} {ps.GrossSalary,15:N2}");
        lines.Add($"  {"TOTAL DEDUCTIONS",-48} {ps.TotalDeductions,15:N2}");
        lines.Add($"  {"NET SALARY PAYABLE",-48} {ps.NetSalary,15:N2}");
        lines.Add(new string('=', 84));
        lines.Add($"Amount in Words: {ps.AmountInWords}");
        lines.Add(string.Empty);
        lines.Add("Authorized Signatory: ___________________________     (System Generated Payslip)");

        await Task.Run(() => WriteSimplePdf(filePath, $"Payslip - {ps.PayslipNumber}", lines), ct);
    }

    public async Task ExportTableToExcelAsync(Guid actingUserId, string sheetName, IReadOnlyList<string> headers, IReadOnlyList<string[]> rows, string filePath, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.ReportExport, ct);

        await Task.Run(() =>
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(filePath)) File.Delete(filePath);

            XNamespace mainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace relNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace pkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
            XNamespace ctNs = "http://schemas.openxmlformats.org/package/2006/content-types";

            var allRows = new List<string[]> { headers.ToArray() };
            allRows.AddRange(rows);

            using var zip = ZipFile.Open(filePath, ZipArchiveMode.Create);
            void WriteEntry(string path, XDocument doc)
            {
                var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
                using var s = entry.Open();
                using var w = new StreamWriter(s, new UTF8Encoding(false));
                doc.Save(w);
            }

            WriteEntry("[Content_Types].xml", new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(ctNs + "Types",
                    new XElement(ctNs + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                    new XElement(ctNs + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                    new XElement(ctNs + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                    new XElement(ctNs + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")))));

            WriteEntry("_rels/.rels", new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(pkgRelNs + "Relationships",
                    new XElement(pkgRelNs + "Relationship", new XAttribute("Id", "rId1"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                        new XAttribute("Target", "xl/workbook.xml")))));

            var cleanSheet = new string(sheetName.Where(c => char.IsLetterOrDigit(c) || c == ' ').Take(28).ToArray());
            if (string.IsNullOrWhiteSpace(cleanSheet)) cleanSheet = "Report";

            WriteEntry("xl/workbook.xml", new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(mainNs + "workbook", new XAttribute(XNamespace.Xmlns + "r", relNs),
                    new XElement(mainNs + "sheets",
                        new XElement(mainNs + "sheet", new XAttribute("name", cleanSheet), new XAttribute("sheetId", "1"), new XAttribute(relNs + "id", "rId1"))))));

            WriteEntry("xl/_rels/workbook.xml.rels", new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(pkgRelNs + "Relationships",
                    new XElement(pkgRelNs + "Relationship", new XAttribute("Id", "rId1"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                        new XAttribute("Target", "worksheets/sheet1.xml")))));

            var sheetData = new XElement(mainNs + "sheetData");
            for (var r = 0; r < allRows.Count; r++)
            {
                var rowEl = new XElement(mainNs + "row", new XAttribute("r", r + 1));
                for (var c = 0; c < allRows[r].Length; c++)
                {
                    var col = GetColName(c);
                    rowEl.Add(new XElement(mainNs + "c",
                        new XAttribute("r", $"{col}{r + 1}"),
                        new XAttribute("t", "inlineStr"),
                        new XElement(mainNs + "is", new XElement(mainNs + "t", allRows[r][c] ?? string.Empty))));
                }
                sheetData.Add(rowEl);
            }
            WriteEntry("xl/worksheets/sheet1.xml", new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(mainNs + "worksheet", sheetData)));
        }, ct);
    }

    public async Task ExportTableToPdfAsync(Guid actingUserId, string reportTitle, string subtitle, IReadOnlyList<string> headers, IReadOnlyList<string[]> rows, string filePath, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.ReportExport, ct);

        var lines = new List<string>
        {
            reportTitle.ToUpperInvariant(),
            subtitle,
            $"Generated: {DateTime.Now:yyyy-MM-dd HH:mm}",
            new string('-', 95),
            string.Join(" | ", headers),
            new string('-', 95)
        };

        foreach (var row in rows.Take(65))
            lines.Add(string.Join(" | ", row.Select(v => (v ?? "").Length > 18 ? (v ?? "")[..18] : (v ?? ""))));

        await Task.Run(() => WriteSimplePdf(filePath, reportTitle, lines), ct);
    }

    /// <summary>
    /// Writes a genuine PDF 1.4 document with standard Courier/Helvetica fonts and proper xref table.
    /// </summary>
    public static void WriteSimplePdf(string filePath, string title, IReadOnlyList<string> lines)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

        var contentSb = new StringBuilder();
        contentSb.AppendLine("BT");
        contentSb.AppendLine("/F1 9 Tf");
        contentSb.AppendLine("40 780 Td");
        contentSb.AppendLine("13 TL");

        foreach (var line in lines.Take(56))
        {
            var escaped = EscapePdfString(line);
            contentSb.AppendLine($"({escaped}) Tj T*");
        }
        contentSb.AppendLine("ET");

        var streamBytes = Encoding.ASCII.GetBytes(contentSb.ToString());

        using var ms = new MemoryStream();
        using var writer = new StreamWriter(ms, Encoding.ASCII, leaveOpen: true);

        writer.WriteLine("%PDF-1.4");
        writer.Flush();

        var offsets = new List<long> { 0 };

        void WriteObj(int id, string body)
        {
            offsets.Add(ms.Position);
            writer.WriteLine($"{id} 0 obj");
            writer.WriteLine(body);
            writer.WriteLine("endobj");
            writer.Flush();
        }

        WriteObj(1, "<< /Type /Catalog /Pages 2 0 R >>");
        WriteObj(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        WriteObj(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>");
        WriteObj(4, "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>");

        offsets.Add(ms.Position);
        writer.WriteLine($"5 0 obj\n<< /Length {streamBytes.Length} >>\nstream");
        writer.Flush();
        ms.Write(streamBytes, 0, streamBytes.Length);
        writer.WriteLine("\nendstream\nendobj");
        writer.Flush();

        var xrefPos = ms.Position;
        writer.WriteLine($"xref\n0 {offsets.Count}");
        writer.WriteLine("0000000000 65535 f ");
        for (var i = 1; i < offsets.Count; i++)
            writer.WriteLine($"{offsets[i]:D10} 00000 n ");

        writer.WriteLine($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF");
        writer.Flush();

        File.WriteAllBytes(filePath, ms.ToArray());
    }

    private static string EscapePdfString(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch == '\\' || ch == '(' || ch == ')') sb.Append('\\').Append(ch);
            else if (ch >= 32 && ch <= 126) sb.Append(ch);
            else sb.Append(' ');
        }
        return sb.ToString();
    }

    private static string GetColName(int index)
    {
        var sb = new StringBuilder();
        var n = index + 1;
        while (n > 0) { var r = (n - 1) % 26; sb.Insert(0, (char)('A' + r)); n = (n - 1) / 26; }
        return sb.ToString();
    }

    public static string NumberToIndianWords(decimal amount)
    {
        var whole = (long)Math.Floor(amount);
        var paise = (int)Math.Round((amount - whole) * 100);
        var words = whole == 0 ? "Zero" : ConvertWholeNumber(whole);
        return paise > 0 ? $"Rupees {words} and {ConvertWholeNumber(paise)} Paise Only" : $"Rupees {words} Only";
    }

    private static string ConvertWholeNumber(long n)
    {
        string[] ones = ["", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten",
            "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen"];
        string[] tens = ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];

        string Below1000(long num)
        {
            var s = string.Empty;
            if (num >= 100) { s += ones[num / 100] + " Hundred "; num %= 100; }
            if (num >= 20) { s += tens[num / 10] + " "; num %= 10; }
            if (num > 0) s += ones[num] + " ";
            return s.Trim();
        }

        var parts = new List<string>();
        if (n >= 10_000_000) { parts.Add(Below1000(n / 10_000_000) + " Crore"); n %= 10_000_000; }
        if (n >= 100_000) { parts.Add(Below1000(n / 100_000) + " Lakh"); n %= 100_000; }
        if (n >= 1_000) { parts.Add(Below1000(n / 1_000) + " Thousand"); n %= 1_000; }
        if (n > 0) parts.Add(Below1000(n));
        return string.Join(" ", parts).Trim();
    }
}
