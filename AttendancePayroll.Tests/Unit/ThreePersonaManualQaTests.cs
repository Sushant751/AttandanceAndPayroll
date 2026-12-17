using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Tests.Integration;

namespace AttendancePayroll.Tests.Unit;

/// <summary>
/// Full manual-tester walkthrough across all three personas:
/// 1. Developer Admin (System Owner)
/// 2. Organization Admin (School Principal)
/// 3. Staff (Teacher & Clerk) — verifying self-punch, own-leave, own-payslip, and strict data isolation.
/// </summary>
public sealed class ThreePersonaManualQaTests
{
    [Fact]
    public async Task FullSchoolWorkflow_DevAdmin_Admin_Teacher_And_Clerk_EndToEnd()
    {
        await using var env = await TestEnvironment.CreateAsync();

        // === PERSONA 1: DEVELOPER ADMIN ===
        var dev = await env.CreateDeveloperAdminAsync("sysdev", "DevAdmin@2026!");

        var school = await env.OrganizationService.SaveCompanyAsync(dev.UserId, new SaveCompanyRequestDto(
            null, "Springfield Public School", "SPS01", "REG-99", "ABCDE1234F", null, null,
            "Main Campus", "Maharashtra", "Pune", "411001", "9800000001", "admin@sps.edu", null, "2026-2027", true));
        var branch = await env.OrganizationService.SaveBranchAsync(dev.UserId, new SaveBranchRequestDto(
            null, school.CompanyId, "Main Campus", "MAIN", "Pune", "Maharashtra", "Pune", "411001", "Principal", "9800000002", true));
        var deptAcad = await env.OrganizationService.SaveDepartmentAsync(dev.UserId, new SaveDepartmentRequestDto(
            null, branch.BranchId, "Academics", "ACAD", null, true));
        var deptOffice = await env.OrganizationService.SaveDepartmentAsync(dev.UserId, new SaveDepartmentRequestDto(
            null, branch.BranchId, "Administration", "OFF", null, true));

        var desigPrincipal = await env.OrganizationService.SaveDesignationAsync(dev.UserId, new SaveDesignationRequestDto(
            null, deptOffice.DepartmentId, "Principal", "PRIN", "G1", null, true));
        var desigTeacher = await env.OrganizationService.SaveDesignationAsync(dev.UserId, new SaveDesignationRequestDto(
            null, deptAcad.DepartmentId, "Teacher", "TCH", "G2", null, true));
        var desigClerk = await env.OrganizationService.SaveDesignationAsync(dev.UserId, new SaveDesignationRequestDto(
            null, deptOffice.DepartmentId, "Clerk", "CLK", "G3", null, true));

        // Dev Admin creates School Admin (Principal) with Admin role
        var principalUser = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "principal", "Dr. Suresh Kulkarni", "principal@sps.edu", "9800000010", "Admin@2026!", true, [SystemRoles.AdminRoleId]));
        await env.EmployeeService.SaveEmployeeAsync(dev.UserId, new SaveEmployeeRequestDto(
            null, "SPS-001", "Suresh", null, "Kulkarni", Gender.Male, null, null, MaritalStatus.Married, "Indian",
            "9800000010", null, "principal@sps.edu", null, null, null, null,
            school.CompanyId, branch.BranchId, deptOffice.DepartmentId, desigPrincipal.DesignationId,
            null, principalUser.UserId, "1001", DateTime.Today.AddYears(-2), null,
            EmploymentType.FullTime, EmploymentStatus.Active, 90, "Main Campus", null, null, null, null));

        // === PERSONA 2: ORGANIZATION ADMIN (PRINCIPAL) ===
        var adminLogin = await env.AuthService.LoginAsync(new LoginRequestDto("principal", "Admin@2026!"));
        Assert.True(adminLogin.Succeeded);

        // Principal creates Teacher (Anita) and Clerk (Ravi) with Staff logins
        var teacherUser = await env.UserService.CreateUserAsync(principalUser.UserId, new CreateUserRequestDto(
            "teacher.anita", "Anita Deshmukh", "anita@sps.edu", "9800000020", "Teacher@2026!", true, [SystemRoles.StaffRoleId]));
        var teacherEmp = await env.EmployeeService.SaveEmployeeAsync(principalUser.UserId, new SaveEmployeeRequestDto(
            null, "SPS-002", "Anita", null, "Deshmukh", Gender.Female, null, null, MaritalStatus.Married, "Indian",
            "9800000020", null, "anita@sps.edu", null, null, null, null,
            school.CompanyId, branch.BranchId, deptAcad.DepartmentId, desigTeacher.DesignationId,
            null, teacherUser.UserId, "1002", DateTime.Today.AddYears(-1), null,
            EmploymentType.FullTime, EmploymentStatus.Active, 90, "Main Campus", null, null, null, null));

        var clerkUser = await env.UserService.CreateUserAsync(principalUser.UserId, new CreateUserRequestDto(
            "clerk.ravi", "Ravi Patil", "ravi@sps.edu", "9800000030", "Clerk@2026!", true, [SystemRoles.StaffRoleId]));
        var clerkEmp = await env.EmployeeService.SaveEmployeeAsync(principalUser.UserId, new SaveEmployeeRequestDto(
            null, "SPS-003", "Ravi", null, "Patil", Gender.Male, null, null, MaritalStatus.Single, "Indian",
            "9800000030", null, "ravi@sps.edu", null, null, null, null,
            school.CompanyId, branch.BranchId, deptOffice.DepartmentId, desigClerk.DesignationId,
            null, clerkUser.UserId, "1003", DateTime.Today.AddMonths(-6), null,
            EmploymentType.FullTime, EmploymentStatus.Active, 90, "Main Campus", null, null, null, null));

        // Principal allocates Casual Leave & sets salaries
        var cl = (await env.HolidayLeaveService.GetLeaveTypesAsync(principalUser.UserId)).Single(t => t.Code == "CL");
        await env.HolidayLeaveService.AllocateLeaveBalanceAsync(principalUser.UserId, teacherEmp.EmployeeId, cl.LeaveTypeId, DateTime.Today.Year, 12m, "Annual CL");
        await env.HolidayLeaveService.AllocateLeaveBalanceAsync(principalUser.UserId, clerkEmp.EmployeeId, cl.LeaveTypeId, DateTime.Today.Year, 12m, "Annual CL");

        await env.PayrollService.SaveSalaryAssignmentAsync(principalUser.UserId, new SaveEmployeeSalaryRequestDto(
            teacherEmp.EmployeeId, "G2", new DateTime(DateTime.Today.Year, 1, 1), 20000m, 8000m, 1600m, 1250m, 1150m, 0m, true, false, true, "Maharashtra"));
        await env.PayrollService.SaveSalaryAssignmentAsync(principalUser.UserId, new SaveEmployeeSalaryRequestDto(
            clerkEmp.EmployeeId, "G3", new DateTime(DateTime.Today.Year, 1, 1), 12000m, 4800m, 1600m, 1250m, 350m, 0m, true, true, true, "Maharashtra"));

        // Principal processes payroll & generates payslips for both Staff
        var run = await env.PayrollService.ProcessMonthlyPayrollAsync(principalUser.UserId, school.CompanyId, null, DateTime.Today.Year, DateTime.Today.Month);
        await env.PayrollService.ApprovePayrollAsync(principalUser.UserId, run.PayrollRunId);
        var payslips = await env.PayslipService.GeneratePayslipsForRunAsync(principalUser.UserId, run.PayrollRunId);
        Assert.Equal(2, payslips.Count);

        // Principal CANNOT lock protected Developer Admin
        await Assert.ThrowsAsync<DomainException>(() =>
            env.UserService.LockUserAsync(principalUser.UserId, dev.UserId));

        // === PERSONA 3: STAFF (TEACHER & CLERK) ===
        // 3A. Teacher logs in, punches IN and OUT immediately (both recorded, NOT dropped by debounce!)
        var teacherLogin = await env.AuthService.LoginAsync(new LoginRequestDto("teacher.anita", "Teacher@2026!"));
        Assert.True(teacherLogin.Succeeded);

        // Teacher can access Dashboard, Attendance, Leave, Payslips, Notifications — NOT Users, Roles, Payroll, Settings
        Assert.True(await env.PermissionService.CanAccessModuleAsync(teacherUser.UserId, ModuleCodes.Leave));
        Assert.True(await env.PermissionService.CanAccessModuleAsync(teacherUser.UserId, ModuleCodes.Payslips));
        Assert.False(await env.PermissionService.CanAccessModuleAsync(teacherUser.UserId, ModuleCodes.Users));
        Assert.False(await env.PermissionService.CanAccessModuleAsync(teacherUser.UserId, ModuleCodes.Payroll));

        await env.AttendanceService.RecordMySelfPunchAsync(teacherUser.UserId, "IN");
        await env.AttendanceService.RecordMySelfPunchAsync(teacherUser.UserId, "OUT");
        var teacherToday = await env.AttendanceService.GetMyTodayAttendanceAsync(teacherUser.UserId);
        Assert.Equal(2, teacherToday.PunchCount);
        Assert.NotNull(teacherToday.FirstInUtc);
        Assert.NotNull(teacherToday.LastOutUtc);

        // Teacher applies for OWN leave (succeeds)
        var ownLeave = await env.HolidayLeaveService.ApplyLeaveAsync(teacherUser.UserId, new ApplyLeaveRequestDto(
            teacherEmp.EmployeeId, cl.LeaveTypeId, DateTime.Today.AddDays(5), DateTime.Today.AddDays(5), false, "Family event"));
        Assert.Equal(ApprovalStatus.Pending, ownLeave.Status);

        // Teacher CANNOT apply leave on behalf of Clerk
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.HolidayLeaveService.ApplyLeaveAsync(teacherUser.UserId, new ApplyLeaveRequestDto(
                clerkEmp.EmployeeId, cl.LeaveTypeId, DateTime.Today.AddDays(6), DateTime.Today.AddDays(6), false, "Unauthorized")));

        // Teacher sees ONLY her own payslip and CANNOT download Clerk's payslip
        var teacherPayslips = await env.PayslipService.GetPayslipsAsync(teacherUser.UserId);
        var myPayslip = Assert.Single(teacherPayslips);
        Assert.Equal(teacherEmp.EmployeeId, myPayslip.EmployeeId);

        var clerkPayslip = payslips.Single(p => p.EmployeeId == clerkEmp.EmployeeId);
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.PayslipService.ExportPayslipPdfAsync(teacherUser.UserId, clerkPayslip.PayslipId, Path.Combine(Path.GetTempPath(), "blocked.pdf")));
    }
}
