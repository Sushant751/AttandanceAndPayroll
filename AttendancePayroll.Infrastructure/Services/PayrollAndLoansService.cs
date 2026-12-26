using System.Text.Json;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Data;
using AttendancePayroll.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Services;

public sealed class PayrollAndLoansService : IPayrollService, ILoanService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IAttendanceService _attendanceService;
    private readonly IPermissionService _permissions;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;
    private readonly IUnitOfWork _unitOfWork;

    public PayrollAndLoansService(
        AttendancePayrollDbContext db,
        IAttendanceService attendanceService,
        IPermissionService permissions,
        INotificationService notifications,
        IAuditLogService audit,
        IUnitOfWork unitOfWork)
    {
        _db = db;
        _attendanceService = attendanceService;
        _permissions = permissions;
        _notifications = notifications;
        _audit = audit;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<EmployeeSalaryAssignmentDto>> GetSalaryAssignmentsAsync(Guid actingUserId, Guid? employeeId = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollView, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.EmployeeSalaryAssignments.AsNoTracking().Include(a => a.Employee).Where(a => a.IsActive);
        if (scope.HasValue) q = q.Where(a => a.Employee.CompanyId == scope.Value);
        if (employeeId.HasValue && employeeId.Value != Guid.Empty) q = q.Where(a => a.EmployeeId == employeeId.Value);

        var rows = await q.OrderBy(a => a.Employee.EmployeeCode).ThenByDescending(a => a.EffectiveFrom).ToListAsync(ct);
        return rows.Select(a => new EmployeeSalaryAssignmentDto(
            a.AssignmentId, a.EmployeeId, a.Employee.EmployeeCode, a.Employee.FullName, a.SalaryGrade,
            a.EffectiveFrom, a.BasicSalary, a.HraAmount, a.ConveyanceAmount, a.MedicalAllowance,
            a.SpecialAllowance, a.OtherAllowances, a.MonthlyGross, a.MonthlyCtc,
            a.IsPfApplicable, a.IsEsiApplicable, a.IsPtApplicable, a.StateForPt)).ToList();
    }

    public async Task<EmployeeSalaryAssignmentDto> SaveSalaryAssignmentAsync(Guid actingUserId, SaveEmployeeSalaryRequestDto request, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollProcess, ct);
        if (request.BasicSalary <= 0) throw new ValidationException("Basic Salary must be greater than zero.");

        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == request.EmployeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), request.EmployeeId);
        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, emp.CompanyId, ct);

        // Close previous active assignments cleanly for effective-date revision history
        var previous = await _db.EmployeeSalaryAssignments
            .Where(a => a.EmployeeId == request.EmployeeId && a.IsActive)
            .ToListAsync(ct);
        foreach (var prev in previous)
        {
            prev.IsActive = false;
            prev.EffectiveTo = request.EffectiveFrom.Date.AddDays(-1);
        }

        var gross = RoundMoney(request.BasicSalary + request.HraAmount + request.ConveyanceAmount +
                               request.MedicalAllowance + request.SpecialAllowance + request.OtherAllowances);

        var entity = new EmployeeSalaryAssignment
        {
            AssignmentId = Guid.NewGuid(),
            EmployeeId = request.EmployeeId,
            SalaryGrade = request.SalaryGrade?.Trim(),
            EffectiveFrom = request.EffectiveFrom.Date,
            BasicSalary = RoundMoney(request.BasicSalary),
            HraAmount = RoundMoney(request.HraAmount),
            ConveyanceAmount = RoundMoney(request.ConveyanceAmount),
            MedicalAllowance = RoundMoney(request.MedicalAllowance),
            SpecialAllowance = RoundMoney(request.SpecialAllowance),
            OtherAllowances = RoundMoney(request.OtherAllowances),
            MonthlyGross = gross,
            MonthlyCtc = gross,
            IsPfApplicable = request.IsPfApplicable,
            IsEsiApplicable = request.IsEsiApplicable,
            IsPtApplicable = request.IsPtApplicable,
            StateForPt = string.IsNullOrWhiteSpace(request.StateForPt) ? "Maharashtra" : request.StateForPt.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedBy = actingUserId
        };

        await _db.EmployeeSalaryAssignments.AddAsync(entity, ct);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "SalaryAssigned", ModuleCodes.Payroll,
            nameof(EmployeeSalaryAssignment), entity.AssignmentId.ToString(), null,
            new { emp.EmployeeCode, entity.BasicSalary, entity.MonthlyGross, entity.EffectiveFrom },
            $"Assigned monthly salary structure (Gross: {entity.MonthlyGross:N2}) to '{emp.FullName}'.", ct);

        return new EmployeeSalaryAssignmentDto(entity.AssignmentId, entity.EmployeeId, emp.EmployeeCode, emp.FullName,
            entity.SalaryGrade, entity.EffectiveFrom, entity.BasicSalary, entity.HraAmount, entity.ConveyanceAmount,
            entity.MedicalAllowance, entity.SpecialAllowance, entity.OtherAllowances, entity.MonthlyGross, entity.MonthlyCtc,
            entity.IsPfApplicable, entity.IsEsiApplicable, entity.IsPtApplicable, entity.StateForPt);
    }

    public async Task<IReadOnlyList<StatutoryConfigDto>> GetStatutoryConfigsAsync(Guid actingUserId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollView, ct);
        return await _db.StatutoryConfigurations.AsNoTracking()
            .OrderBy(s => s.ConfigType).ThenByDescending(s => s.EffectiveFrom)
            .Select(s => new StatutoryConfigDto(
                s.ConfigId, s.ConfigType, s.StateCode, s.VersionLabel, s.EffectiveFrom, s.EffectiveTo,
                s.EmployeeRatePercent, s.EmployerRatePercent, s.WageCeiling, s.SlabsJson, s.Notes, s.IsActive))
            .ToListAsync(ct);
    }

    public async Task<StatutoryConfigDto> SaveStatutoryConfigAsync(Guid actingUserId, StatutoryConfigDto config, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.StatutoryConfigure, ct);

        StatutoryConfiguration entity;
        if (config.ConfigId == Guid.Empty)
        {
            entity = new StatutoryConfiguration
            {
                ConfigId = Guid.NewGuid(),
                CreatedAtUtc = DateTime.UtcNow,
                CreatedBy = actingUserId
            };
            await _db.StatutoryConfigurations.AddAsync(entity, ct);
        }
        else
        {
            entity = await _db.StatutoryConfigurations.FirstOrDefaultAsync(s => s.ConfigId == config.ConfigId, ct)
                ?? throw new EntityNotFoundException(nameof(StatutoryConfiguration), config.ConfigId);
        }

        entity.ConfigType = config.ConfigType.Trim().ToUpperInvariant();
        entity.StateCode = string.IsNullOrWhiteSpace(config.StateCode) ? "ALL" : config.StateCode.Trim();
        entity.VersionLabel = config.VersionLabel.Trim();
        entity.EffectiveFrom = config.EffectiveFrom.Date;
        entity.EffectiveTo = config.EffectiveTo?.Date;
        entity.EmployeeRatePercent = config.EmployeeRatePercent;
        entity.EmployerRatePercent = config.EmployerRatePercent;
        entity.WageCeiling = config.WageCeiling;
        entity.SlabsJson = string.IsNullOrWhiteSpace(config.SlabsJson) ? "[]" : config.SlabsJson.Trim();
        entity.Notes = config.Notes?.Trim();
        entity.IsActive = config.IsActive;

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "StatutoryConfigUpdated", ModuleCodes.Payroll,
            nameof(StatutoryConfiguration), entity.ConfigId.ToString(), null,
            new { entity.ConfigType, entity.StateCode, entity.VersionLabel, entity.EmployeeRatePercent, entity.WageCeiling },
            $"Updated statutory configuration '{entity.ConfigType} ({entity.VersionLabel})'.", ct);

        return new StatutoryConfigDto(entity.ConfigId, entity.ConfigType, entity.StateCode, entity.VersionLabel,
            entity.EffectiveFrom, entity.EffectiveTo, entity.EmployeeRatePercent, entity.EmployerRatePercent,
            entity.WageCeiling, entity.SlabsJson, entity.Notes, entity.IsActive);
    }

    public async Task<IReadOnlyList<PayrollRunDto>> GetPayrollRunsAsync(Guid actingUserId, int? year = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollView, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.PayrollRuns.AsNoTracking().Include(r => r.Company).Include(r => r.Branch).AsQueryable();
        if (scope.HasValue) q = q.Where(r => r.CompanyId == scope.Value);
        if (year.HasValue) q = q.Where(r => r.Year == year.Value);

        return await q.OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).ThenByDescending(r => r.ProcessedAtUtc)
            .Select(r => new PayrollRunDto(
                r.PayrollRunId, r.CompanyId, r.Company.CompanyName, r.BranchId,
                r.Branch != null ? r.Branch.BranchName : "All Branches",
                r.Year, r.Month, r.Status, r.TotalEmployees, r.TotalGross, r.TotalDeductions, r.TotalNetPay,
                r.ProcessedAtUtc, r.ApprovedAtUtc, r.LockedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetExistingUnlockedPayrollEmployeesAsync(
        Guid actingUserId, Guid companyId, int year, int month, Guid? employeeId = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollView, ct);

        var q = _db.PayrollDetails.AsNoTracking()
            .Include(d => d.Employee)
            .Include(d => d.PayrollRun)
            .Where(d => d.PayrollRun.CompanyId == companyId
                        && d.PayrollRun.Year == year
                        && d.PayrollRun.Month == month
                        && d.PayrollRun.Status != PayrollRunStatus.Locked);

        if (employeeId.HasValue && employeeId.Value != Guid.Empty)
            q = q.Where(d => d.EmployeeId == employeeId.Value);

        var rows = await q
            .Select(d => new { d.Employee.FirstName, d.Employee.LastName, d.Employee.EmployeeCode })
            .Distinct()
            .ToListAsync(ct);

        return rows
            .Select(x => $"{x.FirstName} {x.LastName} ({x.EmployeeCode})")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n)
            .ToList();
    }

    public async Task<PayrollRunDto> ProcessMonthlyPayrollAsync(
        Guid actingUserId, Guid companyId, Guid? branchId, int year, int month,
        Guid? employeeId = null, bool replaceExistingUnlocked = false, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollProcess, ct);
        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, companyId, ct);

        // Guard: do not process if period is locked (for single employee, check only if THAT employee is locked)
        var lockedRun = employeeId.HasValue && employeeId.Value != Guid.Empty
            ? await _db.PayrollRuns.AsNoTracking().AnyAsync(r =>
                r.CompanyId == companyId && r.Year == year && r.Month == month && r.Status == PayrollRunStatus.Locked
                && r.Details.Any(d => d.EmployeeId == employeeId.Value), ct)
            : await _db.PayrollRuns.AsNoTracking().AnyAsync(r =>
                r.CompanyId == companyId && r.BranchId == branchId && r.Year == year && r.Month == month && r.Status == PayrollRunStatus.Locked, ct);
        if (lockedRun)
            throw new DomainException($"Payroll for {year}-{month:D2} is locked. Unlock it first before reprocessing.");

        var periodEnd = new DateTime(year, month, DateTime.DaysInMonth(year, month));
        var daysInMonth = (decimal)DateTime.DaysInMonth(year, month);

        var empQuery = _db.Employees.AsNoTracking()
            .Where(e => !e.IsDeleted && e.CompanyId == companyId && e.EmploymentStatus == EmploymentStatus.Active);
        if (branchId.HasValue && branchId.Value != Guid.Empty)
            empQuery = empQuery.Where(e => e.BranchId == branchId.Value);
        if (employeeId.HasValue && employeeId.Value != Guid.Empty)
            empQuery = empQuery.Where(e => e.EmployeeId == employeeId.Value);

        var employees = await empQuery.OrderBy(e => e.EmployeeCode).ToListAsync(ct);
        if (employees.Count == 0)
            throw new DomainException("No active employees found for the selected criteria.");

        var targetEmpIds = employees.Select(e => e.EmployeeId).ToList();

        // Check if unlocked payroll already exists for any target employee in this month
        var existingDetails = await _db.PayrollDetails
            .Include(d => d.Employee)
            .Include(d => d.PayrollRun)
            .Include(d => d.Earnings)
            .Include(d => d.Deductions)
            .Where(d => d.PayrollRun.CompanyId == companyId
                        && d.PayrollRun.Year == year
                        && d.PayrollRun.Month == month
                        && d.PayrollRun.Status != PayrollRunStatus.Locked
                        && targetEmpIds.Contains(d.EmployeeId))
            .ToListAsync(ct);

        if (existingDetails.Count > 0)
        {
            if (!replaceExistingUnlocked)
            {
                var names = string.Join(", ", existingDetails.Select(d => d.Employee.FullName).Distinct());
                throw new DomainException($"Payroll for {year}-{month:D2} is already processed for: {names}. Confirm delete & re-process to replace.");
            }

            // Ensure no generated payslip still references any old payroll detail
            var oldDetailIds = existingDetails.Select(d => d.PayrollDetailId).ToList();
            var blockingSlip = await _db.Payslips.AsNoTracking()
                .Include(p => p.Employee)
                .FirstOrDefaultAsync(p => oldDetailIds.Contains(p.PayrollDetailId), ct);
            if (blockingSlip is not null)
            {
                throw new DomainException(
                    $"Cannot delete & re-process: Payslip '{blockingSlip.PayslipNumber}' already exists for '{blockingSlip.Employee.FullName}' ({year}-{month:D2}). Delete that payslip with a remark in Tab 4 first.");
            }

            var affectedRunIds = existingDetails.Select(d => d.PayrollRunId).Distinct().ToList();
            foreach (var old in existingDetails)
            {
                _db.PayrollEarnings.RemoveRange(old.Earnings);
                _db.PayrollDeductions.RemoveRange(old.Deductions);
                _db.PayrollDetails.Remove(old);
            }
            await _db.SaveChangesAsync(ct);

            // Clean up empty parent runs or recalculate totals on partial runs
            var affectedRuns = await _db.PayrollRuns
                .Include(r => r.Details)
                .Where(r => affectedRunIds.Contains(r.PayrollRunId))
                .ToListAsync(ct);
            foreach (var r in affectedRuns)
            {
                if (r.Details.Count == 0)
                {
                    _db.PayrollRuns.Remove(r);
                }
                else
                {
                    r.TotalEmployees = r.Details.Count;
                    r.TotalGross = r.Details.Sum(x => x.GrossEarnings);
                    r.TotalDeductions = r.Details.Sum(x => x.TotalDeductions);
                    r.TotalNetPay = r.Details.Sum(x => x.NetSalary);
                }
            }
            await _db.SaveChangesAsync(ct);

            await _audit.LogAsync(actingUserId, null, "PayrollDeletedForReprocess", ModuleCodes.Payroll,
                nameof(PayrollRun), $"{year}-{month:D2}", null,
                new { ReplacedEmployees = existingDetails.Select(d => d.Employee.EmployeeCode).Distinct().ToList() },
                $"Deleted previous unlocked payroll for {existingDetails.Count} employee record(s) in {year}-{month:D2} before re-processing.", ct);
        }

        // Load effective statutory configurations as of periodEnd
        var activeStatConfigs = await _db.StatutoryConfigurations.AsNoTracking()
            .Where(s => s.IsActive && s.EffectiveFrom <= periodEnd && (s.EffectiveTo == null || s.EffectiveTo >= periodEnd))
            .OrderByDescending(s => s.EffectiveFrom)
            .ToListAsync(ct);

        var epfConfig = activeStatConfigs.FirstOrDefault(s => s.ConfigType == "EPF");
        var esiConfig = activeStatConfigs.FirstOrDefault(s => s.ConfigType == "ESI");
        var tdsConfig = activeStatConfigs.FirstOrDefault(s => s.ConfigType == "TDS");

        return await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var run = new PayrollRun
            {
                PayrollRunId = Guid.NewGuid(),
                CompanyId = companyId,
                BranchId = branchId,
                Year = year,
                Month = month,
                Status = PayrollRunStatus.PreviewGenerated,
                ProcessedAtUtc = DateTime.UtcNow,
                ProcessedBy = actingUserId
            };
            await _db.PayrollRuns.AddAsync(run, token);

            decimal totalGross = 0m, totalDeductions = 0m, totalNet = 0m;
            int processedCount = 0;

            var periodStart = new DateTime(year, month, 1);
            var companyEmpIds = employees.Select(e => e.EmployeeId).ToList();
            var anyAttendanceExistsForCompanyMonth = await _db.AttendanceRecords.AsNoTracking()
                .AnyAsync(r => companyEmpIds.Contains(r.EmployeeId) && r.AttendanceDate >= periodStart && r.AttendanceDate <= periodEnd, token);

            foreach (var emp in employees)
            {
                var salary = await _db.EmployeeSalaryAssignments.AsNoTracking()
                    .Where(a => a.EmployeeId == emp.EmployeeId && a.IsActive && a.EffectiveFrom <= periodEnd)
                    .OrderByDescending(a => a.EffectiveFrom)
                    .FirstOrDefaultAsync(token);

                if (salary is null) continue;

                // Load actual daily attendance records for this employee in the payroll month
                var dailyRecords = await _db.AttendanceRecords.AsNoTracking()
                    .Where(r => r.EmployeeId == emp.EmployeeId && r.AttendanceDate >= periodStart && r.AttendanceDate <= periodEnd)
                    .ToListAsync(token);

                var approvedLeaves = await _db.LeaveApplications.AsNoTracking()
                    .Include(a => a.LeaveType)
                    .Where(a => a.EmployeeId == emp.EmployeeId && a.Status == ApprovalStatus.Approved &&
                                a.FromDate <= periodEnd && a.ToDate >= periodStart)
                    .ToListAsync(token);

                var paidLeaveDays = approvedLeaves.Where(a => a.LeaveType.IsPaid).Sum(a => a.TotalDays);
                var unpaidLwpDays = approvedLeaves.Where(a => !a.LeaveType.IsPaid).Sum(a => a.TotalDays);

                var summary = await _db.AttendanceSummaries.AsNoTracking()
                    .FirstOrDefaultAsync(s => s.EmployeeId == emp.EmployeeId && s.Year == year && s.Month == month, token);

                decimal payableDays;
                decimal unpaidDays;
                decimal otHours = await _db.OvertimeRecords.AsNoTracking()
                    .Where(o => o.EmployeeId == emp.EmployeeId && o.OvertimeDate >= periodStart && o.OvertimeDate <= periodEnd && o.ApprovalStatus == ApprovalStatus.Approved)
                    .SumAsync(o => o.Hours, token);

                if (dailyRecords.Count > 0)
                {
                    // Calculate payable days strictly from actual daily attendance records
                    decimal presentFull = dailyRecords.Count(r =>
                        r.Status is AttendanceStatus.Present or AttendanceStatus.WorkFromHome or AttendanceStatus.OnDuty
                            or AttendanceStatus.Holiday or AttendanceStatus.WeeklyOff);
                    decimal halfDays = dailyRecords.Count(r => r.Status == AttendanceStatus.HalfDay) * 0.5m;
                    decimal leaveRecordDays = dailyRecords.Count(r => r.Status == AttendanceStatus.Leave);

                    // Paid leave days not already counted in AttendanceRecords
                    decimal paidLeaveContribution = Math.Max(paidLeaveDays, Math.Max(0m, leaveRecordDays - unpaidLwpDays));
                    payableDays = Math.Clamp(presentFull + halfDays + paidLeaveContribution, 0m, daysInMonth);
                    unpaidDays = Math.Max(0m, daysInMonth - payableDays);
                }
                else if (summary is not null && (summary.PayableDays > 0 || summary.AbsentDays > 0 || summary.UnpaidLeaveDays > 0))
                {
                    payableDays = Math.Clamp(summary.PayableDays, 0m, daysInMonth);
                    unpaidDays = Math.Max(0m, daysInMonth - payableDays);
                    if (otHours == 0m) otHours = summary.TotalOvertimeHours;
                }
                else if (anyAttendanceExistsForCompanyMonth)
                {
                    // Attendance IS being tracked this month, and this employee has 0 attendance records
                    payableDays = Math.Clamp(paidLeaveDays, 0m, daysInMonth);
                    unpaidDays = Math.Max(0m, daysInMonth - payableDays);
                }
                else
                {
                    // No attendance records exist anywhere for this month yet: fall back to full month minus approved LWP
                    unpaidDays = Math.Min(daysInMonth, unpaidLwpDays);
                    payableDays = Math.Max(0m, daysInMonth - unpaidDays);
                }

                // Pro-rata earnings calculation using decimal precision
                var ratio = daysInMonth > 0 ? payableDays / daysInMonth : 0m;
                var earnedBasic = RoundMoney(salary.BasicSalary * ratio);
                var earnedHra = RoundMoney(salary.HraAmount * ratio);
                var earnedConv = RoundMoney(salary.ConveyanceAmount * ratio);
                var earnedMed = RoundMoney(salary.MedicalAllowance * ratio);
                var earnedSpecial = RoundMoney(salary.SpecialAllowance * ratio);
                var earnedOther = RoundMoney(salary.OtherAllowances * ratio);

                var unpaidLeaveDeduction = RoundMoney(salary.MonthlyGross * (unpaidDays / daysInMonth));

                // Overtime pay
                decimal otAmount = 0m;
                if (otHours > 0m)
                {
                    var hourlyRate = salary.BasicSalary / (daysInMonth * 8m);
                    var avgMultiplier = await _db.OvertimeRecords.AsNoTracking()
                        .Where(o => o.EmployeeId == emp.EmployeeId && o.OvertimeDate.Year == year && o.OvertimeDate.Month == month && o.ApprovalStatus == ApprovalStatus.Approved)
                        .Select(o => (decimal?)o.RateMultiplier)
                        .FirstOrDefaultAsync(token) ?? 1.5m;
                    otAmount = RoundMoney(hourlyRate * otHours * avgMultiplier);
                }

                var grossEarnings = RoundMoney(earnedBasic + earnedHra + earnedConv + earnedMed + earnedSpecial + earnedOther + otAmount);

                // Statutory Deductions (from configurable DB versions — zero hardcoded rates)
                decimal pfEmp = 0m, pfEr = 0m;
                if (salary.IsPfApplicable && epfConfig is not null)
                {
                    var pfWage = epfConfig.WageCeiling > 0 ? Math.Min(earnedBasic, epfConfig.WageCeiling) : earnedBasic;
                    pfEmp = RoundMoney(pfWage * epfConfig.EmployeeRatePercent / 100m);
                    pfEr = RoundMoney(pfWage * epfConfig.EmployerRatePercent / 100m);
                }

                decimal esiEmp = 0m, esiEr = 0m;
                if (salary.IsEsiApplicable && esiConfig is not null && (esiConfig.WageCeiling <= 0 || salary.MonthlyGross <= esiConfig.WageCeiling))
                {
                    esiEmp = Math.Ceiling(grossEarnings * esiConfig.EmployeeRatePercent / 100m);
                    esiEr = Math.Ceiling(grossEarnings * esiConfig.EmployerRatePercent / 100m);
                }

                decimal ptAmount = 0m;
                if (salary.IsPtApplicable)
                {
                    var state = salary.StateForPt ?? "Maharashtra";
                    var ptConfig = activeStatConfigs.FirstOrDefault(s => s.ConfigType == "PT" && string.Equals(s.StateCode, state, StringComparison.OrdinalIgnoreCase))
                                   ?? activeStatConfigs.FirstOrDefault(s => s.ConfigType == "PT");
                    if (ptConfig is not null)
                        ptAmount = EvaluatePtSlab(grossEarnings, ptConfig.SlabsJson);
                }

                decimal tdsAmount = 0m;
                if (tdsConfig is not null)
                {
                    tdsAmount = EvaluateMonthlyTds(grossEarnings * 12m, tdsConfig.SlabsJson);
                }

                // Active Loan EMI deduction
                var activeLoans = await _db.EmployeeLoans.AsNoTracking()
                    .Where(l => l.EmployeeId == emp.EmployeeId && (l.Status == LoanStatus.Disbursed || l.Status == LoanStatus.Active) && l.OutstandingBalance > 0)
                    .ToListAsync(token);
                var loanDeduction = RoundMoney(activeLoans.Sum(l => Math.Min(l.MonthlyEmi, l.OutstandingBalance)));

                var empTotalDeductions = RoundMoney(pfEmp + esiEmp + ptAmount + tdsAmount + loanDeduction);
                var netSalary = Math.Max(0m, RoundMoney(grossEarnings - empTotalDeductions));

                var detail = new PayrollDetail
                {
                    PayrollDetailId = Guid.NewGuid(),
                    PayrollRunId = run.PayrollRunId,
                    EmployeeId = emp.EmployeeId,
                    WorkingDays = daysInMonth,
                    PayableDays = payableDays,
                    UnpaidDays = unpaidDays,
                    OvertimeHours = otHours,
                    OvertimeAmount = otAmount,
                    GrossEarnings = grossEarnings,
                    PfEmployee = pfEmp,
                    PfEmployer = pfEr,
                    EsiEmployee = esiEmp,
                    EsiEmployer = esiEr,
                    ProfessionalTax = ptAmount,
                    TdsAmount = tdsAmount,
                    LoanDeduction = loanDeduction,
                    UnpaidLeaveDeduction = unpaidLeaveDeduction,
                    TotalDeductions = empTotalDeductions,
                    NetSalary = netSalary
                };

                void AddEarning(string code, string name, decimal amt)
                {
                    if (amt > 0) detail.Earnings.Add(new PayrollEarning { PayrollEarningId = Guid.NewGuid(), PayrollDetailId = detail.PayrollDetailId, ComponentCode = code, ComponentName = name, Amount = amt });
                }
                void AddDed(string code, string name, decimal amt)
                {
                    if (amt > 0) detail.Deductions.Add(new PayrollDeduction { PayrollDeductionId = Guid.NewGuid(), PayrollDetailId = detail.PayrollDetailId, ComponentCode = code, ComponentName = name, Amount = amt });
                }

                AddEarning("BASIC", "Basic Salary", earnedBasic);
                AddEarning("HRA", "House Rent Allowance", earnedHra);
                AddEarning("CONV", "Conveyance Allowance", earnedConv);
                AddEarning("MED", "Medical Allowance", earnedMed);
                AddEarning("SPECIAL", "Special Allowance", earnedSpecial);
                AddEarning("OTHER", "Other Allowances", earnedOther);
                AddEarning("OT", "Overtime Pay", otAmount);

                AddDed("PF", "Provident Fund (EPF)", pfEmp);
                AddDed("ESI", "Employee State Insurance (ESI)", esiEmp);
                AddDed("PT", "Professional Tax", ptAmount);
                AddDed("TDS", "Tax Deducted at Source (TDS)", tdsAmount);
                AddDed("LOAN", "Loan / Advance EMI", loanDeduction);

                await _db.PayrollDetails.AddAsync(detail, token);

                totalGross += grossEarnings;
                totalDeductions += empTotalDeductions;
                totalNet += netSalary;
                processedCount++;
            }

            if (processedCount == 0)
                throw new DomainException("No active employees have a salary structure assigned for this period.");

            run.TotalEmployees = processedCount;
            run.TotalGross = RoundMoney(totalGross);
            run.TotalDeductions = RoundMoney(totalDeductions);
            run.TotalNetPay = RoundMoney(totalNet);

            await _unitOfWork.SaveChangesAsync(token);

            await _audit.LogAsync(actingUserId, null, "PayrollProcessed", ModuleCodes.Payroll,
                nameof(PayrollRun), run.PayrollRunId.ToString(), null,
                new { Year = year, Month = month, run.TotalEmployees, run.TotalGross, run.TotalNetPay },
                $"Processed payroll for {year}-{month:D2} ({run.TotalEmployees} employees, Net Pay: {run.TotalNetPay:N2}).", token);

            var compName = await _db.Companies.Where(c => c.CompanyId == companyId).Select(c => c.CompanyName).FirstOrDefaultAsync(token) ?? "";
            var branchName = branchId.HasValue ? (await _db.Branches.Where(b => b.BranchId == branchId.Value).Select(b => b.BranchName).FirstOrDefaultAsync(token) ?? "") : "All Branches";

            return new PayrollRunDto(run.PayrollRunId, run.CompanyId, compName, run.BranchId, branchName,
                run.Year, run.Month, run.Status, run.TotalEmployees, run.TotalGross, run.TotalDeductions, run.TotalNetPay,
                run.ProcessedAtUtc, run.ApprovedAtUtc, run.LockedAtUtc);
        }, ct);
    }

    public async Task<IReadOnlyList<PayrollDetailDto>> GetPayrollDetailsAsync(Guid actingUserId, Guid payrollRunId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollView, ct);
        var rows = await _db.PayrollDetails.AsNoTracking()
            .Include(d => d.Employee).ThenInclude(e => e.Department)
            .Include(d => d.Employee).ThenInclude(e => e.Designation)
            .Where(d => d.PayrollRunId == payrollRunId)
            .OrderBy(d => d.Employee.EmployeeCode)
            .ToListAsync(ct);

        return rows.Select(d => new PayrollDetailDto(
            d.PayrollDetailId, d.EmployeeId, d.Employee.EmployeeCode, d.Employee.FullName,
            d.Employee.Department.DepartmentName, d.Employee.Designation.DesignationName,
            d.WorkingDays, d.PayableDays, d.UnpaidDays, d.OvertimeHours, d.OvertimeAmount,
            d.BonusAmount, d.ArrearsAmount, d.GrossEarnings, d.PfEmployee, d.PfEmployer,
            d.EsiEmployee, d.EsiEmployer, d.ProfessionalTax, d.TdsAmount, d.LoanDeduction,
            d.UnpaidLeaveDeduction, d.TotalDeductions, d.NetSalary)).ToList();
    }

    public async Task<PayrollDetailDto> UpdatePayrollDetailAsync(Guid actingUserId, UpdatePayrollDetailRequestDto request, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollProcess, ct);

        var detail = await _db.PayrollDetails
            .Include(d => d.PayrollRun).ThenInclude(r => r.Details)
            .Include(d => d.Employee).ThenInclude(e => e.Department)
            .Include(d => d.Employee).ThenInclude(e => e.Designation)
            .Include(d => d.Earnings)
            .Include(d => d.Deductions)
            .FirstOrDefaultAsync(d => d.PayrollDetailId == request.PayrollDetailId, ct)
            ?? throw new EntityNotFoundException(nameof(PayrollDetail), request.PayrollDetailId);

        if (detail.PayrollRun.Status == PayrollRunStatus.Locked)
            throw new DomainException("This payroll run is locked. Unlock it first before editing employee payroll.");

        var daysInMonth = detail.WorkingDays > 0 ? detail.WorkingDays : DateTime.DaysInMonth(detail.PayrollRun.Year, detail.PayrollRun.Month);
        var payableDays = Math.Clamp(request.PayableDays, 0m, daysInMonth);
        var unpaidDays = Math.Max(0m, daysInMonth - payableDays);

        var periodEnd = new DateTime(detail.PayrollRun.Year, detail.PayrollRun.Month, DateTime.DaysInMonth(detail.PayrollRun.Year, detail.PayrollRun.Month));
        var salary = await _db.EmployeeSalaryAssignments.AsNoTracking()
            .Where(a => a.EmployeeId == detail.EmployeeId && a.IsActive && a.EffectiveFrom <= periodEnd)
            .OrderByDescending(a => a.EffectiveFrom)
            .FirstOrDefaultAsync(ct);

        decimal baseGross;
        var ratio = daysInMonth > 0 ? payableDays / daysInMonth : 0m;

        _db.PayrollEarnings.RemoveRange(detail.Earnings);
        if (salary is not null)
        {
            var earnedBasic = RoundMoney(salary.BasicSalary * ratio);
            var earnedHra = RoundMoney(salary.HraAmount * ratio);
            var earnedConv = RoundMoney(salary.ConveyanceAmount * ratio);
            var earnedMed = RoundMoney(salary.MedicalAllowance * ratio);
            var earnedSpec = RoundMoney(salary.SpecialAllowance * ratio);
            var earnedOther = RoundMoney(salary.OtherAllowances * ratio);
            baseGross = RoundMoney(earnedBasic + earnedHra + earnedConv + earnedMed + earnedSpec + earnedOther + detail.OvertimeAmount);

            void AddEarn(string code, string name, decimal amt)
            {
                if (amt <= 0m) return;
                _db.PayrollEarnings.Add(new PayrollEarning
                {
                    PayrollEarningId = Guid.NewGuid(),
                    PayrollDetailId = detail.PayrollDetailId,
                    ComponentCode = code,
                    ComponentName = name,
                    Amount = amt
                });
            }
            AddEarn("BASIC", "Basic Salary", earnedBasic);
            AddEarn("HRA", "House Rent Allowance", earnedHra);
            AddEarn("CONV", "Conveyance Allowance", earnedConv);
            AddEarn("MED", "Medical Allowance", earnedMed);
            AddEarn("SPEC", "Special Allowance", earnedSpec);
            AddEarn("OTHER", "Other Allowances", earnedOther);
            AddEarn("OT", "Overtime Pay", detail.OvertimeAmount);
            AddEarn("BONUS", "Bonus / Incentive", Math.Max(0m, request.BonusAmount));
            AddEarn("ARREARS", "Arrears", Math.Max(0m, request.ArrearsAmount));
            detail.UnpaidLeaveDeduction = RoundMoney(salary.MonthlyGross * (unpaidDays / daysInMonth));
        }
        else
        {
            baseGross = detail.GrossEarnings - detail.BonusAmount - detail.ArrearsAmount;
        }

        detail.PayableDays = payableDays;
        detail.UnpaidDays = unpaidDays;
        detail.BonusAmount = Math.Max(0m, RoundMoney(request.BonusAmount));
        detail.ArrearsAmount = Math.Max(0m, RoundMoney(request.ArrearsAmount));
        detail.GrossEarnings = RoundMoney(baseGross + detail.BonusAmount + detail.ArrearsAmount);

        detail.PfEmployee = Math.Max(0m, RoundMoney(request.PfEmployee));
        detail.EsiEmployee = Math.Max(0m, RoundMoney(request.EsiEmployee));
        detail.ProfessionalTax = Math.Max(0m, RoundMoney(request.ProfessionalTax));
        detail.TdsAmount = Math.Max(0m, RoundMoney(request.TdsAmount));
        detail.LoanDeduction = Math.Max(0m, RoundMoney(request.LoanDeduction));
        detail.TotalDeductions = RoundMoney(detail.PfEmployee + detail.EsiEmployee + detail.ProfessionalTax + detail.TdsAmount + detail.LoanDeduction);
        detail.NetSalary = Math.Max(0m, RoundMoney(detail.GrossEarnings - detail.TotalDeductions));

        _db.PayrollDeductions.RemoveRange(detail.Deductions);
        void AddDed(string code, string name, decimal amt)
        {
            if (amt <= 0m) return;
            _db.PayrollDeductions.Add(new PayrollDeduction
            {
                PayrollDeductionId = Guid.NewGuid(),
                PayrollDetailId = detail.PayrollDetailId,
                ComponentCode = code,
                ComponentName = name,
                Amount = amt
            });
        }
        AddDed("EPF", "Provident Fund (EPF)", detail.PfEmployee);
        AddDed("ESI", "Employee State Insurance (ESI)", detail.EsiEmployee);
        AddDed("PT", "Professional Tax (PT)", detail.ProfessionalTax);
        AddDed("TDS", "Income Tax (TDS)", detail.TdsAmount);
        AddDed("LOAN", "Loan / Advance EMI", detail.LoanDeduction);

        detail.PayrollRun.TotalGross = detail.PayrollRun.Details.Sum(x => x.GrossEarnings);
        detail.PayrollRun.TotalDeductions = detail.PayrollRun.Details.Sum(x => x.TotalDeductions);
        detail.PayrollRun.TotalNetPay = detail.PayrollRun.Details.Sum(x => x.NetSalary);
        if (detail.PayrollRun.Status == PayrollRunStatus.Approved)
            detail.PayrollRun.Status = PayrollRunStatus.PreviewGenerated;

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "PayrollDetailEdited", ModuleCodes.Payroll,
            nameof(PayrollDetail), detail.PayrollDetailId.ToString(), null,
            new { detail.Employee.EmployeeCode, detail.PayableDays, detail.GrossEarnings, detail.TotalDeductions, detail.NetSalary, request.Remarks },
            $"Edited payroll for '{detail.Employee.FullName}' ({detail.PayrollRun.Year}-{detail.PayrollRun.Month:D2}): Net {detail.NetSalary:N2}.", ct);

        return new PayrollDetailDto(
            detail.PayrollDetailId, detail.EmployeeId, detail.Employee.EmployeeCode, detail.Employee.FullName,
            detail.Employee.Department.DepartmentName, detail.Employee.Designation.DesignationName,
            detail.WorkingDays, detail.PayableDays, detail.UnpaidDays, detail.OvertimeHours, detail.OvertimeAmount,
            detail.BonusAmount, detail.ArrearsAmount, detail.GrossEarnings,
            detail.PfEmployee, detail.PfEmployer, detail.EsiEmployee, detail.EsiEmployer,
            detail.ProfessionalTax, detail.TdsAmount, detail.LoanDeduction, detail.UnpaidLeaveDeduction,
            detail.TotalDeductions, detail.NetSalary);
    }

    public async Task ApprovePayrollAsync(Guid actingUserId, Guid payrollRunId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollApprove, ct);
        var run = await _db.PayrollRuns.FirstOrDefaultAsync(r => r.PayrollRunId == payrollRunId, ct)
            ?? throw new EntityNotFoundException(nameof(PayrollRun), payrollRunId);

        if (run.Status == PayrollRunStatus.Locked)
            throw new DomainException("Locked payroll run cannot be re-approved.");

        run.Status = PayrollRunStatus.Approved;
        run.ApprovedBy = actingUserId;
        run.ApprovedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _notifications.CreateAsync(null, NotificationCategory.Payroll,
            $"Payroll Approved ({run.Year}-{run.Month:D2})",
            $"Monthly payroll for {run.TotalEmployees} employees (Net Pay: {run.TotalNetPay:N2}) has been approved.", ct);

        await _audit.LogAsync(actingUserId, null, "PayrollApproved", ModuleCodes.Payroll,
            nameof(PayrollRun), run.PayrollRunId.ToString(), null, new { run.Year, run.Month, run.TotalNetPay },
            $"Approved payroll run for {run.Year}-{run.Month:D2}.", ct);
    }

    public async Task LockPayrollAsync(Guid actingUserId, Guid payrollRunId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollLock, ct);

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var run = await _db.PayrollRuns.Include(r => r.Details)
                .FirstOrDefaultAsync(r => r.PayrollRunId == payrollRunId, token)
                ?? throw new EntityNotFoundException(nameof(PayrollRun), payrollRunId);

            if (run.Status != PayrollRunStatus.Approved)
                throw new DomainException("Only an Approved payroll run can be locked.");

            // Apply Loan EMI deductions permanently when locking payroll
            foreach (var detail in run.Details.Where(d => d.LoanDeduction > 0))
            {
                var remaining = detail.LoanDeduction;
                var loans = await _db.EmployeeLoans
                    .Where(l => l.EmployeeId == detail.EmployeeId && (l.Status == LoanStatus.Disbursed || l.Status == LoanStatus.Active) && l.OutstandingBalance > 0)
                    .OrderBy(l => l.ApplicationDate)
                    .ToListAsync(token);

                foreach (var loan in loans)
                {
                    if (remaining <= 0) break;
                    var deduct = Math.Min(remaining, Math.Min(loan.MonthlyEmi, loan.OutstandingBalance));
                    loan.OutstandingBalance = RoundMoney(loan.OutstandingBalance - deduct);
                    loan.Status = loan.OutstandingBalance <= 0 ? LoanStatus.Closed : LoanStatus.Active;
                    if (loan.Status == LoanStatus.Closed) loan.ClosedDate = DateTime.UtcNow.Date;
                    remaining -= deduct;

                    await _db.LoanTransactions.AddAsync(new LoanTransaction
                    {
                        LoanTransactionId = Guid.NewGuid(),
                        LoanId = loan.LoanId,
                        TransactionType = "PayrollEmi",
                        Amount = deduct,
                        BalanceAfter = loan.OutstandingBalance,
                        PayrollRunId = run.PayrollRunId,
                        TransactionDateUtc = DateTime.UtcNow,
                        Remarks = $"Payroll EMI deduction for {run.Year}-{run.Month:D2}."
                    }, token);
                }
            }

            run.Status = PayrollRunStatus.Locked;
            run.LockedBy = actingUserId;
            run.LockedAtUtc = DateTime.UtcNow;

            await _unitOfWork.SaveChangesAsync(token);

            await _audit.LogAsync(actingUserId, null, "PayrollLocked", ModuleCodes.Payroll,
                nameof(PayrollRun), run.PayrollRunId.ToString(), null, new { run.Year, run.Month },
                $"Locked payroll run for {run.Year}-{run.Month:D2}.", token);
        }, ct);
    }

    public async Task ReopenPayrollAsync(Guid actingUserId, Guid payrollRunId, string reason, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.PayrollReopen, ct);
        if (string.IsNullOrWhiteSpace(reason)) throw new ValidationException("A reason is mandatory to reopen a locked payroll period.");

        var run = await _db.PayrollRuns.FirstOrDefaultAsync(r => r.PayrollRunId == payrollRunId, ct)
            ?? throw new EntityNotFoundException(nameof(PayrollRun), payrollRunId);

        run.Status = PayrollRunStatus.Reopened;
        run.ReopenReason = reason.Trim();
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "PayrollReopened", ModuleCodes.Payroll,
            nameof(PayrollRun), run.PayrollRunId.ToString(), new { Status = "Locked" }, new { Status = "Reopened", Reason = reason.Trim() },
            $"Reopened locked payroll {run.Year}-{run.Month:D2}: {reason.Trim()}", ct);
    }

    // PHASE 10: LOANS & SALARY ADVANCES
    public async Task<IReadOnlyList<EmployeeLoanDto>> GetLoansAsync(Guid actingUserId, Guid? employeeId = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LoanView, ct);
        var q = _db.EmployeeLoans.AsNoTracking().Include(l => l.Employee).AsQueryable();
        if (employeeId.HasValue && employeeId.Value != Guid.Empty) q = q.Where(l => l.EmployeeId == employeeId.Value);

        var rows = await q.OrderByDescending(l => l.ApplicationDate).ToListAsync(ct);
        return rows.Select(l => new EmployeeLoanDto(
            l.LoanId, l.EmployeeId, l.Employee.EmployeeCode, l.Employee.FullName, l.LoanType,
            l.PrincipalAmount, l.AnnualInterestRatePercent, l.TenureMonths, l.MonthlyEmi,
            l.TotalPayable, l.OutstandingBalance, l.ApplicationDate, l.DisbursedDate, l.Status, l.Remarks)).ToList();
    }

    public async Task<EmployeeLoanDto> CreateLoanAsync(Guid actingUserId, CreateLoanRequestDto request, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LoanAdd, ct);
        if (request.PrincipalAmount <= 0 || request.TenureMonths <= 0)
            throw new ValidationException("Principal amount and tenure months must be positive.");

        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == request.EmployeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), request.EmployeeId);
        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, emp.CompanyId, ct);

        var totalInterest = RoundMoney(request.PrincipalAmount * (request.AnnualInterestRatePercent / 100m) * (request.TenureMonths / 12m));
        var totalPayable = RoundMoney(request.PrincipalAmount + totalInterest);
        var emi = RoundMoney(totalPayable / request.TenureMonths);

        var loan = new EmployeeLoan
        {
            LoanId = Guid.NewGuid(),
            EmployeeId = request.EmployeeId,
            LoanType = request.LoanType,
            PrincipalAmount = RoundMoney(request.PrincipalAmount),
            AnnualInterestRatePercent = request.AnnualInterestRatePercent,
            TenureMonths = request.TenureMonths,
            MonthlyEmi = emi,
            TotalPayable = totalPayable,
            OutstandingBalance = totalPayable,
            ApplicationDate = DateTime.UtcNow.Date,
            Status = LoanStatus.Pending,
            Remarks = request.Remarks?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        await _db.EmployeeLoans.AddAsync(loan, ct);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "LoanCreated", ModuleCodes.Loans,
            nameof(EmployeeLoan), loan.LoanId.ToString(), null,
            new { emp.EmployeeCode, loan.LoanType, loan.PrincipalAmount, loan.MonthlyEmi, loan.TenureMonths },
            $"Created {loan.LoanType} of {loan.PrincipalAmount:N2} for '{emp.FullName}'.", ct);

        return new EmployeeLoanDto(loan.LoanId, loan.EmployeeId, emp.EmployeeCode, emp.FullName, loan.LoanType,
            loan.PrincipalAmount, loan.AnnualInterestRatePercent, loan.TenureMonths, loan.MonthlyEmi,
            loan.TotalPayable, loan.OutstandingBalance, loan.ApplicationDate, loan.DisbursedDate, loan.Status, loan.Remarks);
    }

    public async Task ApproveAndDisburseLoanAsync(Guid actingUserId, Guid loanId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LoanApprove, ct);
        var loan = await _db.EmployeeLoans.Include(l => l.Employee).FirstOrDefaultAsync(l => l.LoanId == loanId, ct)
            ?? throw new EntityNotFoundException(nameof(EmployeeLoan), loanId);

        loan.Status = LoanStatus.Disbursed;
        loan.ApprovedBy = actingUserId;
        loan.DisbursedDate = DateTime.UtcNow.Date;

        await _db.LoanTransactions.AddAsync(new LoanTransaction
        {
            LoanTransactionId = Guid.NewGuid(),
            LoanId = loan.LoanId,
            TransactionType = "Disbursement",
            Amount = loan.PrincipalAmount,
            BalanceAfter = loan.OutstandingBalance,
            TransactionDateUtc = DateTime.UtcNow,
            Remarks = "Loan approved and disbursed."
        }, ct);

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "LoanDisbursed", ModuleCodes.Loans,
            nameof(EmployeeLoan), loan.LoanId.ToString(), null, new { loan.PrincipalAmount, loan.MonthlyEmi },
            $"Approved and disbursed loan for '{loan.Employee.FullName}'.", ct);
    }

    public async Task EarlySettleLoanAsync(Guid actingUserId, Guid loanId, string? remarks, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LoanApprove, ct);
        var loan = await _db.EmployeeLoans.FirstOrDefaultAsync(l => l.LoanId == loanId, ct)
            ?? throw new EntityNotFoundException(nameof(EmployeeLoan), loanId);

        var settledAmount = loan.OutstandingBalance;
        loan.OutstandingBalance = 0m;
        loan.Status = LoanStatus.Settled;
        loan.ClosedDate = DateTime.UtcNow.Date;

        await _db.LoanTransactions.AddAsync(new LoanTransaction
        {
            LoanTransactionId = Guid.NewGuid(),
            LoanId = loan.LoanId,
            TransactionType = "EarlySettlement",
            Amount = settledAmount,
            BalanceAfter = 0m,
            TransactionDateUtc = DateTime.UtcNow,
            Remarks = remarks ?? "Early loan settlement."
        }, ct);

        await _db.SaveChangesAsync(ct);
    }

    internal static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal EvaluatePtSlab(decimal monthlyGross, string slabsJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(slabsJson);
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var min = item.GetProperty("MinGross").GetDecimal();
                var max = item.GetProperty("MaxGross").GetDecimal();
                if (monthlyGross >= min && monthlyGross <= max)
                    return RoundMoney(item.GetProperty("FixedTax").GetDecimal());
            }
        }
        catch { /* Invalid JSON falls back to 0 */ }
        return 0m;
    }

    private static decimal EvaluateMonthlyTds(decimal projectedAnnualGross, string slabsJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(slabsJson);
            decimal annualTax = 0m;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var min = item.GetProperty("MinAnnual").GetDecimal();
                var max = item.GetProperty("MaxAnnual").GetDecimal();
                var rate = item.GetProperty("RatePercent").GetDecimal();

                if (projectedAnnualGross > min)
                {
                    var taxableInSlab = Math.Min(projectedAnnualGross, max) - min;
                    if (taxableInSlab > 0)
                        annualTax += taxableInSlab * rate / 100m;
                }
            }
            return RoundMoney(annualTax / 12m);
        }
        catch
        {
            return 0m;
        }
    }
}
