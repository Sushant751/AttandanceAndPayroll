namespace AttendancePayroll.Domain.Constants;

public static class PermissionCodes
{
    // Phase 1: Dashboard
    public const string DashboardView = "DASHBOARD.VIEW";

    // Phase 1: User Management
    public const string UserView = "USER.VIEW";
    public const string UserAdd = "USER.ADD";
    public const string UserEdit = "USER.EDIT";
    public const string UserDelete = "USER.DELETE";
    public const string UserActivate = "USER.ACTIVATE";
    public const string UserDeactivate = "USER.DEACTIVATE";
    public const string UserLock = "USER.LOCK";
    public const string UserUnlock = "USER.UNLOCK";
    public const string UserResetPassword = "USER.RESET_PASSWORD";

    // Phase 1: Role Management
    public const string RoleView = "ROLE.VIEW";
    public const string RoleAdd = "ROLE.ADD";
    public const string RoleEdit = "ROLE.EDIT";
    public const string RoleDelete = "ROLE.DELETE";
    public const string RoleActivate = "ROLE.ACTIVATE";
    public const string RoleDeactivate = "ROLE.DEACTIVATE";

    // Phase 1: Permission Management
    public const string PermissionView = "PERMISSION.VIEW";
    public const string PermissionAssign = "PERMISSION.ASSIGN";
    public const string PermissionOverride = "PERMISSION.OVERRIDE";

    // Phase 1: Audit Logs & Login History
    public const string AuditView = "AUDIT.VIEW";
    public const string AuditExport = "AUDIT.EXPORT";
    public const string LoginHistoryView = "LOGIN_HISTORY.VIEW";

    // Phase 1: System Settings
    public const string SystemView = "SYSTEM.VIEW";
    public const string SystemConfigure = "SYSTEM.CONFIGURE";
    public const string SystemBackup = "SYSTEM.BACKUP";
    public const string SystemRestore = "SYSTEM.RESTORE";

    // Phase 2: Organization (Company, Branch, Department, Designation)
    public const string CompanyView = "COMPANY.VIEW";
    public const string CompanyAdd = "COMPANY.ADD";
    public const string CompanyEdit = "COMPANY.EDIT";
    public const string BranchView = "BRANCH.VIEW";
    public const string BranchAdd = "BRANCH.ADD";
    public const string BranchEdit = "BRANCH.EDIT";
    public const string DepartmentView = "DEPARTMENT.VIEW";
    public const string DepartmentAdd = "DEPARTMENT.ADD";
    public const string DepartmentEdit = "DEPARTMENT.EDIT";
    public const string DesignationView = "DESIGNATION.VIEW";
    public const string DesignationAdd = "DESIGNATION.ADD";
    public const string DesignationEdit = "DESIGNATION.EDIT";

    // Phase 2: Employee Management
    public const string EmployeeView = "EMPLOYEE.VIEW";
    public const string EmployeeAdd = "EMPLOYEE.ADD";
    public const string EmployeeEdit = "EMPLOYEE.EDIT";
    public const string EmployeeDelete = "EMPLOYEE.DELETE";
    public const string EmployeeSensitiveView = "EMPLOYEE.SENSITIVE_VIEW";

    // Phase 3: Shift & Work Schedule Management
    public const string ShiftView = "SHIFT.VIEW";
    public const string ShiftAdd = "SHIFT.ADD";
    public const string ShiftEdit = "SHIFT.EDIT";
    public const string ShiftAssign = "SHIFT.ASSIGN";

    // Phase 4: Holiday & Leave Management
    public const string HolidayView = "HOLIDAY.VIEW";
    public const string HolidayManage = "HOLIDAY.MANAGE";
    public const string LeaveView = "LEAVE.VIEW";
    public const string LeaveAdd = "LEAVE.ADD";
    public const string LeaveEdit = "LEAVE.EDIT";
    public const string LeaveApprove = "LEAVE.APPROVE";
    public const string LeavePolicyManage = "LEAVE.POLICY";

    // Phase 5: Biometric Device Management
    public const string BiometricView = "BIOMETRIC.VIEW";
    public const string BiometricAdd = "BIOMETRIC.ADD";
    public const string BiometricEdit = "BIOMETRIC.EDIT";
    public const string BiometricDelete = "BIOMETRIC.DELETE";
    public const string BiometricSync = "BIOMETRIC.SYNC";

    // Phase 6 & 7: Attendance & Overtime
    public const string AttendanceView = "ATTENDANCE.VIEW";
    public const string AttendanceAdd = "ATTENDANCE.ADD";
    public const string AttendanceEdit = "ATTENDANCE.EDIT";
    public const string AttendanceApprove = "ATTENDANCE.APPROVE";
    public const string AttendanceExport = "ATTENDANCE.EXPORT";
    public const string OvertimeView = "OVERTIME.VIEW";
    public const string OvertimeApprove = "OVERTIME.APPROVE";

    // Phase 8, 9, 10, 11: Payroll, Statutory, Loans & Payslips
    public const string PayrollView = "PAYROLL.VIEW";
    public const string PayrollProcess = "PAYROLL.PROCESS";
    public const string PayrollApprove = "PAYROLL.APPROVE";
    public const string PayrollLock = "PAYROLL.LOCK";
    public const string PayrollReopen = "PAYROLL.REOPEN";
    public const string PayrollExport = "PAYROLL.EXPORT";
    public const string StatutoryConfigure = "STATUTORY.CONFIGURE";
    public const string LoanView = "LOAN.VIEW";
    public const string LoanAdd = "LOAN.ADD";
    public const string LoanApprove = "LOAN.APPROVE";
    public const string PayslipView = "PAYSLIP.VIEW";
    public const string PayslipGenerate = "PAYSLIP.GENERATE";

    // Phase 12, 13, 14: Reports, Notifications & Backup
    public const string ReportView = "REPORT.VIEW";
    public const string ReportExport = "REPORT.EXPORT";
    public const string NotificationView = "NOTIFICATION.VIEW";
    public const string BackupCreate = "BACKUP.CREATE";
    public const string BackupRestore = "BACKUP.RESTORE";
}
