using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Tests.Unit;

public sealed class EnterpriseEndToEndTests
{
    private static async Task<(Guid CompanyId, Guid BranchId, Guid DeptId, Guid DesigId, EmployeeProfileDto Employee)> SeedOrgAndEmployeeAsync(
        TestEnvironment env, Guid devId, string code = "EMP001", string bioId = "101")
    {
        var comp = await env.OrganizationService.SaveCompanyAsync(devId, new SaveCompanyRequestDto(
            null, "Acme Enterprise Pvt Ltd", "ACME", "REG-01", "ABCDE1234F", "TAN123", "27ABCDE1234F1Z5",
            "Mumbai HQ", "Maharashtra", "Mumbai", "400001", "9876543210", "hr@acme.local", null, "2026-2027", true));

        var branch = await env.OrganizationService.SaveBranchAsync(devId, new SaveBranchRequestDto(
            null, comp.CompanyId, "Mumbai Main", "MUM", "BKC", "Maharashtra", "Mumbai", "400051", "Manager", "9876543211", true));

        var dept = await env.OrganizationService.SaveDepartmentAsync(devId, new SaveDepartmentRequestDto(
            null, branch.BranchId, "Engineering", "ENG", null, true));

        var desig = await env.OrganizationService.SaveDesignationAsync(devId, new SaveDesignationRequestDto(
            null, dept.DepartmentId, "Software Engineer", "SE", "G3", "Core dev", true));

        var emp = await env.EmployeeService.SaveEmployeeAsync(devId, new SaveEmployeeRequestDto(
            null, code, "Rahul", null, "Sharma", Gender.Male, new DateTime(1995, 5, 10), "O+", MaritalStatus.Single, "Indian",
            "9820012345", null, $"{code.ToLower()}@acme.local", "Mumbai", "Mumbai", null, null,
            comp.CompanyId, branch.BranchId, dept.DepartmentId, desig.DesignationId, null, null, bioId,
            new DateTime(2025, 1, 1), null, EmploymentType.FullTime, EmploymentStatus.Active, 90, "Mumbai",
            "ABCDE1234F", "123456789012", "100999888777", null));

        return (comp.CompanyId, branch.BranchId, dept.DepartmentId, desig.DesignationId, emp);
    }

    [Fact]
    public async Task EmployeeLifecycle_EncryptionTransferPromotionAndTermination_WorkEndToEnd()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();
        var (compId, branchId, deptId, desigId, emp) = await SeedOrgAndEmployeeAsync(env, dev.UserId);

        // Verify PAN/Aadhaar are encrypted in database (never stored plaintext!)
        var rawEntity = await env.DbContext.Employees.AsNoTracking().FirstAsync(e => e.EmployeeId == emp.EmployeeId);
        Assert.NotEqual("ABCDE1234F", rawEntity.PanEncrypted);
        Assert.StartsWith("ENC:V1:", rawEntity.PanEncrypted);
        Assert.Equal("ABCDE1234F", emp.PanDisplay); // Developer Admin has EMPLOYEE.SENSITIVE_VIEW

        // Add encrypted bank account
        var bank = await env.EmployeeService.AddBankAccountAsync(dev.UserId, new SaveBankAccountRequestDto(
            emp.EmployeeId, "Rahul Sharma", "HDFC Bank", "50100123456789", "HDFC0000123", "BKC", true));
        Assert.Equal("****6789", bank.AccountNumberDisplay);

        // Promote employee & verify history
        var seniorDesig = await env.OrganizationService.SaveDesignationAsync(dev.UserId, new SaveDesignationRequestDto(
            null, deptId, "Senior Engineer", "SSE", "G4", null, true));

        await env.EmployeeService.TransferOrPromoteAsync(dev.UserId, new EmployeeTransferRequestDto(
            emp.EmployeeId, branchId, deptId, seniorDesig.DesignationId, DateTime.Today, "Annual promotion"), isPromotion: true);

        await env.EmployeeService.ChangeStatusAsync(dev.UserId, new EmployeeStatusChangeRequestDto(
            emp.EmployeeId, EmploymentStatus.Terminated, DateTime.Today, "Policy termination"));

        var profile = await env.EmployeeService.GetProfileAsync(dev.UserId, emp.EmployeeId);
        Assert.Equal(EmploymentStatus.Terminated, profile.EmploymentStatus);
        Assert.True(profile.Histories.Count >= 3); // Joined + Promoted + Terminated
    }

    [Fact]
    public async Task BiometricSync_HandlesDuplicatesOfflineBufferingAndUnmappedUsers()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();
        var (_, branchId, _, _, emp) = await SeedOrgAndEmployeeAsync(env, dev.UserId, "EMP002", "202");

        var device = await env.BiometricService.SaveDeviceAsync(dev.UserId, new SaveBiometricDeviceRequestDto(
            null, "Main Gate FP", "Simulated", "SIM-100", "SN-SIM-001", "127.0.0.1", 4370,
            BiometricConnectionType.Simulated, null, branchId, "Gate 1", 5, true));

        var day = new DateTime(2026, 6, 15);
        env.SimulatedBiometric.QueueSimulatedEvents(device.DeviceId,
        [
            new BiometricRawEventDto("202", IndiaTime.ToUtc(day.AddHours(9)), "Fingerprint", "IN"),
            new BiometricRawEventDto("202", IndiaTime.ToUtc(day.AddHours(18)), "Fingerprint", "OUT"),
            new BiometricRawEventDto("999", IndiaTime.ToUtc(day.AddHours(9).AddMinutes(10)), "Fingerprint", "IN") // Unmapped user
        ]);

        // 1. Offline failure test
        env.SimulatedBiometric.SetSimulatedOffline(device.DeviceId, true);
        var failedSync = await env.BiometricService.SyncDeviceAsync(dev.UserId, device.DeviceId);
        Assert.False(failedSync.Succeeded);

        // 2. Back online -> buffered events sync cleanly
        env.SimulatedBiometric.SetSimulatedOffline(device.DeviceId, false);
        var sync1 = await env.BiometricService.SyncDeviceAsync(dev.UserId, device.DeviceId);
        Assert.True(sync1.Succeeded);
        Assert.Equal(3, sync1.EventsFetched);
        Assert.Equal(2, sync1.EventsProcessed);
        Assert.Equal(1, sync1.UnmappedUsersCount);

        // 3. Re-sync same events -> 100% duplicates skipped via idempotency keys
        var sync2 = await env.BiometricService.SyncDeviceAsync(dev.UserId, device.DeviceId);
        Assert.True(sync2.Succeeded);
        Assert.Equal(0, sync2.EventsProcessed);
        Assert.Equal(3, sync2.DuplicatesSkipped);

        // 4. Attendance record calculated from synced punches
        var records = await env.AttendanceService.GetDailyAttendanceAsync(dev.UserId, day, day, emp.EmployeeId);
        var rec = Assert.Single(records);
        Assert.Equal(AttendanceStatus.Present, rec.Status);
        Assert.Equal(9.0m, rec.NetWorkedHours);
    }

    [Fact]
    public async Task AttendanceEngine_CalculatesNightShiftLateMissingPunchHolidayAndOvertime()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();
        var (compId, branchId, _, _, emp) = await SeedOrgAndEmployeeAsync(env, dev.UserId, "EMP003", "303");

        // Create Overnight Night Shift (22:00 -> 06:00 next day, 8h working, 15m grace)
        var nightShift = await env.ShiftService.SaveShiftAsync(dev.UserId, new SaveShiftRequestDto(
            null, compId, "Night Shift", "NIGHT", ShiftType.Night,
            new TimeSpan(22, 0, 0), new TimeSpan(6, 0, 0), null, null,
            8.0m, 4.0m, 15, 15, 15, true, true, 30, "Sunday", true));

        await env.ShiftService.AssignShiftAsync(dev.UserId, new AssignShiftRequestDto(
            nightShift.ShiftId, emp.EmployeeId, null, null, new DateTime(2026, 6, 1), null, "Night crew"));

        // Overnight punches in IST: IN 2026-06-10 22:30 IST (30m late) -> OUT 2026-06-11 08:30 IST (10h total -> 2h OT!)
        var shiftDay = new DateTime(2026, 6, 10);
        await env.AttendanceService.RecordManualPunchAsync(dev.UserId, new ManualPunchRequestDto(emp.EmployeeId, IndiaTime.ToUtc(shiftDay.AddHours(22).AddMinutes(30)), "IN", null));
        await env.AttendanceService.RecordManualPunchAsync(dev.UserId, new ManualPunchRequestDto(emp.EmployeeId, IndiaTime.ToUtc(shiftDay.AddDays(1).AddHours(8).AddMinutes(30)), "OUT", null));

        var nightRec = await env.AttendanceService.CalculateDailyAttendanceAsync(emp.EmployeeId, shiftDay);
        Assert.Equal(AttendanceStatus.Present, nightRec.Status);
        Assert.Equal(10.0m, nightRec.NetWorkedHours);
        Assert.Equal(30, nightRec.LateMinutes);
        Assert.Equal(2.0m, nightRec.OvertimeHours);

        // Missing punch day (single punch only in IST)
        var missDay = new DateTime(2026, 6, 12);
        await env.AttendanceService.RecordManualPunchAsync(dev.UserId, new ManualPunchRequestDto(emp.EmployeeId, IndiaTime.ToUtc(missDay.AddHours(22)), "IN", null));
        var missRec = await env.AttendanceService.CalculateDailyAttendanceAsync(emp.EmployeeId, missDay);
        Assert.Equal(AttendanceStatus.MissingPunch, missRec.Status);
        Assert.True(missRec.IsMissingPunch);

        // Holiday calendar day
        var cal = await env.HolidayLeaveService.CreateCalendarAsync(dev.UserId, compId, branchId, "2026 Holidays", 2026, "Sunday");
        var holDay = new DateTime(2026, 6, 15);
        await env.HolidayLeaveService.AddHolidayAsync(dev.UserId, cal.HolidayCalendarId, "Company Day", holDay, HolidayType.Company, false, null);
        var holRec = await env.AttendanceService.CalculateDailyAttendanceAsync(emp.EmployeeId, holDay);
        Assert.Equal(AttendanceStatus.Holiday, holRec.Status);
    }

    [Fact]
    public async Task PayrollEngine_CalculatesIndiaStatutoryLoanDeductionLockingAndPdfPayslip()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();
        var (compId, _, _, _, emp) = await SeedOrgAndEmployeeAsync(env, dev.UserId, "EMP004", "404");

        // Assign salary: Gross 20,000 (eligible for EPF, ESI <= 21,000, Maharashtra PT = 200)
        await env.PayrollService.SaveSalaryAssignmentAsync(dev.UserId, new SaveEmployeeSalaryRequestDto(
            emp.EmployeeId, "G2", new DateTime(2026, 1, 1),
            12000m, 4800m, 1600m, 1250m, 350m, 0m, true, true, true, "Maharashtra"));

        // Approve 3 days Unpaid Leave (LWP) in June 2026 (30 days -> 27 payable days)
        var leaveTypes = await env.HolidayLeaveService.GetLeaveTypesAsync(dev.UserId);
        var lwpType = leaveTypes.Single(l => l.Code == "LWP");
        var leaveApp = await env.HolidayLeaveService.ApplyLeaveAsync(dev.UserId, new ApplyLeaveRequestDto(
            emp.EmployeeId, lwpType.LeaveTypeId, new DateTime(2026, 6, 10), new DateTime(2026, 6, 12), false, "Personal"));
        await env.HolidayLeaveService.ReviewLeaveAsync(dev.UserId, leaveApp.LeaveApplicationId, true, "Approved LWP");

        // Create & disburse a 10,000 interest-free loan over 10 months (EMI = 1,000)
        var loan = await env.LoanService.CreateLoanAsync(dev.UserId, new CreateLoanRequestDto(
            emp.EmployeeId, LoanType.SalaryAdvance, 10000m, 0m, 10, "Advance"));
        await env.LoanService.ApproveAndDisburseLoanAsync(dev.UserId, loan.LoanId);

        // Process June 2026 payroll
        var run = await env.PayrollService.ProcessMonthlyPayrollAsync(dev.UserId, compId, null, 2026, 6);
        var details = await env.PayrollService.GetPayrollDetailsAsync(dev.UserId, run.PayrollRunId);
        var d = Assert.Single(details);

        Assert.Equal(27m, d.PayableDays);
        Assert.Equal(3m, d.UnpaidDays);
        Assert.Equal(18000m, d.GrossEarnings); // 20,000 * 27/30
        Assert.True(d.PfEmployee > 0);          // 12% of prorated basic (10,800) = 1,296
        Assert.Equal(1296m, d.PfEmployee);
        Assert.True(d.EsiEmployee > 0);         // 0.75% of 18,000 = 135
        Assert.Equal(200m, d.ProfessionalTax);  // Maharashtra slab > 10,000
        Assert.Equal(1000m, d.LoanDeduction);   // Monthly EMI
        Assert.Equal(d.GrossEarnings - d.TotalDeductions, d.NetSalary);

        // Approve & Lock payroll -> Loan balance must reduce by 1,000 and period must be locked
        await env.PayrollService.ApprovePayrollAsync(dev.UserId, run.PayrollRunId);
        await env.PayrollService.LockPayrollAsync(dev.UserId, run.PayrollRunId);

        var loansAfter = await env.LoanService.GetLoansAsync(dev.UserId, emp.EmployeeId);
        Assert.Equal(9000m, Assert.Single(loansAfter).OutstandingBalance);

        // Locked payroll cannot be reprocessed
        await Assert.ThrowsAsync<DomainException>(() =>
            env.PayrollService.ProcessMonthlyPayrollAsync(dev.UserId, compId, null, 2026, 6));

        // Generate & export genuine PDF payslip
        var payslips = await env.PayslipService.GeneratePayslipsForRunAsync(dev.UserId, run.PayrollRunId);
        var ps = Assert.Single(payslips);
        Assert.Contains("Rupees", ps.AmountInWords);

        var pdfPath = Path.Combine(Path.GetTempPath(), $"payslip_test_{Guid.NewGuid():N}.pdf");
        try
        {
            await env.PayslipService.ExportPayslipPdfAsync(dev.UserId, ps.PayslipId, pdfPath);
            Assert.True(File.Exists(pdfPath));
            var header = File.ReadAllText(pdfPath)[..8];
            Assert.StartsWith("%PDF-1.4", header);
        }
        finally
        {
            if (File.Exists(pdfPath)) File.Delete(pdfPath);
        }
    }

    [Fact]
    public async Task SelfServicePunchInOut_WorksForLinkedStaffEmployee()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();
        var (compId, branchId, deptId, desigId, _) = await SeedOrgAndEmployeeAsync(env, dev.UserId, "EMP005", "505");

        // Create Staff login & link to new Employee
        var staffUser = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "staff.self", "Priya Verma", "priya@acme.local", "9820099999", "Staff@2026!", true, [SystemRoles.StaffRoleId]));

        await env.EmployeeService.SaveEmployeeAsync(dev.UserId, new SaveEmployeeRequestDto(
            null, "EMP006", "Priya", null, "Verma", Gender.Female, null, null, MaritalStatus.Single, "Indian",
            "9820099999", null, "priya@acme.local", null, null, null, null,
            compId, branchId, deptId, desigId, null, staffUser.UserId, "506",
            DateTime.Today, null, EmploymentType.FullTime, EmploymentStatus.Active, 90, null,
            null, null, null, null));

        // Staff punches IN from their own login (without needing admin ATTENDANCE.ADD for others)
        var statusBefore = await env.AttendanceService.GetMyTodayAttendanceAsync(staffUser.UserId);
        Assert.True(statusBefore.IsLinkedToEmployee);
        Assert.Equal(0, statusBefore.PunchCount);

        var afterIn = await env.AttendanceService.RecordMySelfPunchAsync(staffUser.UserId, "IN");
        Assert.NotNull(afterIn.FirstInUtc);
        Assert.True(afterIn.PunchCount >= 1);

        var statusAfterIn = await env.AttendanceService.GetMyTodayAttendanceAsync(staffUser.UserId);
        Assert.NotNull(statusAfterIn.FirstInUtc);
        Assert.True(statusAfterIn.IsCurrentlyInWorkplace);
    }
}
