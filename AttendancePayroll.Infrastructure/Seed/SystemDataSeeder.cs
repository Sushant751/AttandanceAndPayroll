using System.Security.Cryptography;
using System.Text;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Seed;

public sealed class SystemDataSeeder
{
    private readonly AttendancePayrollDbContext _dbContext;

    public SystemDataSeeder(AttendancePayrollDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        await SeedRolesAsync(now, ct);
        await SeedPermissionsAsync(ct);
        await SeedDefaultRolePermissionsAsync(now, ct);
        await SeedSystemSettingsAsync(now, ct);
        await SeedLeaveTypesAsync(ct);
        await SeedSalaryComponentsAsync(now, ct);
        await SeedStatutoryConfigurationsAsync(now, ct);
    }

    private async Task SeedRolesAsync(DateTime now, CancellationToken ct)
    {
        var systemRoles = new[]
        {
            new Role
            {
                RoleId = SystemRoles.DeveloperAdminRoleId,
                Name = SystemRoles.DeveloperAdmin,
                NormalizedName = SystemRoles.DeveloperAdmin.ToUpperInvariant(),
                Description = "Full protected system access across all modules, security policies, and configuration.",
                IsSystemRole = true,
                IsProtected = true,
                IsActive = true,
                CreatedAtUtc = now
            },
            new Role
            {
                RoleId = SystemRoles.AdminRoleId,
                Name = SystemRoles.Admin,
                NormalizedName = SystemRoles.Admin.ToUpperInvariant(),
                Description = "Administrative access based on assigned permissions. Cannot modify Developer Admin or protected roles.",
                IsSystemRole = true,
                IsProtected = true,
                IsActive = true,
                CreatedAtUtc = now
            },
            new Role
            {
                RoleId = SystemRoles.StaffRoleId,
                Name = SystemRoles.Staff,
                NormalizedName = SystemRoles.Staff.ToUpperInvariant(),
                Description = "Standard employee self-service access governed by assigned permissions.",
                IsSystemRole = true,
                IsProtected = true,
                IsActive = true,
                CreatedAtUtc = now
            }
        };

        var existingSet = (await _dbContext.Roles.Select(r => r.RoleId).ToListAsync(ct)).ToHashSet();
        foreach (var role in systemRoles)
        {
            if (!existingSet.Contains(role.RoleId))
                await _dbContext.Roles.AddAsync(role, ct);
        }
        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task SeedPermissionsAsync(CancellationToken ct)
    {
        var definitions = GetPermissionDefinitions();
        var existing = await _dbContext.Permissions.ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, ct);

        foreach (var def in definitions)
        {
            if (existing.TryGetValue(def.Code, out var current))
            {
                // Upgrade previously pre-registered Phase 2+ permissions to active now that modules are implemented
                if (current.IsModuleImplemented != def.IsModuleImplemented || current.ModuleName != def.ModuleName)
                {
                    current.IsModuleImplemented = def.IsModuleImplemented;
                    current.ModuleName = def.ModuleName;
                    current.DisplayOrder = def.DisplayOrder;
                }
            }
            else
            {
                await _dbContext.Permissions.AddAsync(def, ct);
            }
        }

        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task SeedDefaultRolePermissionsAsync(DateTime now, CancellationToken ct)
    {
        var allPermissions = await _dbContext.Permissions.AsNoTracking().ToListAsync(ct);
        var byCode = allPermissions.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);

        // Developer Admin gets every defined permission
        await EnsureRolePermissionsAsync(SystemRoles.DeveloperAdminRoleId, allPermissions.Select(p => p.PermissionId), now, ct);

        // Admin default permissions: seed Phase 1 if empty, and upgrade existing Phase 1 DBs with Phase 2-14 Admin defaults once
        var adminHasPhase2 = await _dbContext.RolePermissions
            .AnyAsync(rp => rp.RoleId == SystemRoles.AdminRoleId && rp.Permission.ModuleCode == ModuleCodes.Employees, ct);
        if (!adminHasPhase2)
        {
            var adminDefaultCodes = new[]
            {
                PermissionCodes.DashboardView,
                PermissionCodes.UserView, PermissionCodes.UserAdd, PermissionCodes.UserEdit,
                PermissionCodes.UserActivate, PermissionCodes.UserDeactivate, PermissionCodes.UserLock,
                PermissionCodes.UserUnlock, PermissionCodes.UserResetPassword,
                PermissionCodes.RoleView, PermissionCodes.RoleAdd, PermissionCodes.RoleEdit,
                PermissionCodes.RoleActivate, PermissionCodes.RoleDeactivate,
                PermissionCodes.PermissionView, PermissionCodes.PermissionAssign, PermissionCodes.PermissionOverride,
                PermissionCodes.AuditView, PermissionCodes.AuditExport,
                PermissionCodes.LoginHistoryView,
                PermissionCodes.SystemView,
                PermissionCodes.CompanyView, PermissionCodes.CompanyAdd, PermissionCodes.CompanyEdit,
                PermissionCodes.BranchView, PermissionCodes.BranchAdd, PermissionCodes.BranchEdit,
                PermissionCodes.DepartmentView, PermissionCodes.DepartmentAdd, PermissionCodes.DepartmentEdit,
                PermissionCodes.DesignationView, PermissionCodes.DesignationAdd, PermissionCodes.DesignationEdit,
                PermissionCodes.EmployeeView, PermissionCodes.EmployeeAdd, PermissionCodes.EmployeeEdit, PermissionCodes.EmployeeSensitiveView,
                PermissionCodes.ShiftView, PermissionCodes.ShiftAdd, PermissionCodes.ShiftEdit, PermissionCodes.ShiftAssign,
                PermissionCodes.HolidayView, PermissionCodes.HolidayManage,
                PermissionCodes.LeaveView, PermissionCodes.LeaveAdd, PermissionCodes.LeaveEdit, PermissionCodes.LeaveApprove, PermissionCodes.LeavePolicyManage,
                PermissionCodes.BiometricView, PermissionCodes.BiometricAdd, PermissionCodes.BiometricEdit, PermissionCodes.BiometricSync,
                PermissionCodes.AttendanceView, PermissionCodes.AttendanceAdd, PermissionCodes.AttendanceEdit, PermissionCodes.AttendanceApprove, PermissionCodes.AttendanceExport,
                PermissionCodes.OvertimeView, PermissionCodes.OvertimeApprove,
                PermissionCodes.PayrollView, PermissionCodes.PayrollProcess, PermissionCodes.PayrollApprove, PermissionCodes.PayrollLock, PermissionCodes.PayrollReopen, PermissionCodes.PayrollExport,
                PermissionCodes.LoanView, PermissionCodes.LoanAdd, PermissionCodes.LoanApprove,
                PermissionCodes.PayslipView, PermissionCodes.PayslipGenerate,
                PermissionCodes.ReportView, PermissionCodes.ReportExport,
                PermissionCodes.NotificationView
            };

            var ids = adminDefaultCodes.Where(byCode.ContainsKey).Select(c => byCode[c].PermissionId);
            await EnsureRolePermissionsAsync(SystemRoles.AdminRoleId, ids, now, ct);
        }
        else
        {
            // Ensure existing databases also grant Admin both PAYROLL.LOCK and PAYROLL.REOPEN
            var lockUnlockCodes = new[] { PermissionCodes.PayrollLock, PermissionCodes.PayrollReopen };
            var ids = lockUnlockCodes.Where(byCode.ContainsKey).Select(c => byCode[c].PermissionId);
            await EnsureRolePermissionsAsync(SystemRoles.AdminRoleId, ids, now, ct);
        }

        // Staff default permissions: upgrade existing Phase 1 DBs so Staff gets Leave, Attendance, Payslip & Notification access
        var staffHasPhase2 = await _dbContext.RolePermissions
            .AnyAsync(rp => rp.RoleId == SystemRoles.StaffRoleId && rp.Permission.ModuleCode == ModuleCodes.Leave, ct);
        if (!staffHasPhase2)
        {
            var staffCodes = new[]
            {
                PermissionCodes.DashboardView,
                PermissionCodes.AttendanceView,
                PermissionCodes.LeaveView,
                PermissionCodes.LeaveAdd,
                PermissionCodes.PayslipView,
                PermissionCodes.NotificationView
            };
            var ids = staffCodes.Where(byCode.ContainsKey).Select(c => byCode[c].PermissionId);
            await EnsureRolePermissionsAsync(SystemRoles.StaffRoleId, ids, now, ct);
        }
    }

    private async Task EnsureRolePermissionsAsync(Guid roleId, IEnumerable<Guid> permissionIds, DateTime now, CancellationToken ct)
    {
        var existing = (await _dbContext.RolePermissions
            .Where(rp => rp.RoleId == roleId)
            .Select(rp => rp.PermissionId)
            .ToListAsync(ct))
            .ToHashSet();

        foreach (var pid in permissionIds.Distinct())
        {
            if (!existing.Contains(pid))
            {
                await _dbContext.RolePermissions.AddAsync(new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = pid,
                    AssignedAtUtc = now
                }, ct);
            }
        }
        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task SeedSystemSettingsAsync(DateTime now, CancellationToken ct)
    {
        var defaults = new[]
        {
            new SystemSetting { SettingKey = SettingKeys.CompanyName, SettingValue = "Enterprise Organization", Category = "General", DisplayName = "Company Name", Description = "Organization name displayed in headers and reports.", ValueType = SettingValueType.String, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.ApplicationName, SettingValue = "Attendance & Payroll Management System", Category = "General", DisplayName = "Application Name", Description = "Display title of the desktop application.", ValueType = SettingValueType.String, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.ApplicationVersion, SettingValue = "2.0.0 (Enterprise Production)", Category = "General", DisplayName = "Application Version", Description = "Current installed version.", ValueType = SettingValueType.String, IsReadOnly = true, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.Theme, SettingValue = "Light", Category = "Appearance", DisplayName = "Theme", Description = "Fluent UI application theme (Light or Dark).", ValueType = SettingValueType.String, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.DateFormat, SettingValue = "yyyy-MM-dd", Category = "Localization", DisplayName = "Date Format", Description = "Standard date display format across screens.", ValueType = SettingValueType.String, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.TimeFormat, SettingValue = "HH:mm:ss", Category = "Localization", DisplayName = "Time Format", Description = "Standard time display format across screens.", ValueType = SettingValueType.String, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.SessionTimeoutMinutes, SettingValue = "30", Category = "Security", DisplayName = "Session Timeout (Minutes)", Description = "Automatically sign out inactive users after this duration.", ValueType = SettingValueType.Integer, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.MaxFailedLoginAttempts, SettingValue = "5", Category = "Security", DisplayName = "Maximum Failed Login Attempts", Description = "Lock user accounts after consecutive failed logins.", ValueType = SettingValueType.Integer, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.PasswordMinLength, SettingValue = "8", Category = "Password Policy", DisplayName = "Minimum Password Length", Description = "Minimum number of characters required for passwords.", ValueType = SettingValueType.Integer, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.PasswordRequireUppercase, SettingValue = "true", Category = "Password Policy", DisplayName = "Require Uppercase Letter", Description = "Passwords must contain at least one uppercase letter (A-Z).", ValueType = SettingValueType.Boolean, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.PasswordRequireLowercase, SettingValue = "true", Category = "Password Policy", DisplayName = "Require Lowercase Letter", Description = "Passwords must contain at least one lowercase letter (a-z).", ValueType = SettingValueType.Boolean, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.PasswordRequireDigit, SettingValue = "true", Category = "Password Policy", DisplayName = "Require Numeric Digit", Description = "Passwords must contain at least one digit (0-9).", ValueType = SettingValueType.Boolean, IsReadOnly = false, UpdatedAtUtc = now },
            new SystemSetting { SettingKey = SettingKeys.PasswordRequireSpecialChar, SettingValue = "true", Category = "Password Policy", DisplayName = "Require Special Character", Description = "Passwords must contain at least one symbol (e.g. !@#$%).", ValueType = SettingValueType.Boolean, IsReadOnly = false, UpdatedAtUtc = now }
        };

        var existingKeys = (await _dbContext.SystemSettings.Select(s => s.SettingKey).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var setting in defaults)
        {
            if (!existingKeys.Contains(setting.SettingKey))
                await _dbContext.SystemSettings.AddAsync(setting, ct);
        }

        // Update version label if present
        var ver = await _dbContext.SystemSettings.FirstOrDefaultAsync(s => s.SettingKey == SettingKeys.ApplicationVersion, ct);
        if (ver is not null) ver.SettingValue = "2.0.0 (Enterprise Production)";

        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task SeedLeaveTypesAsync(CancellationToken ct)
    {
        var types = new[]
        {
            new LeaveType { LeaveTypeId = CreateDeterministicGuid("LT_CL"), Code = "CL", Name = "Casual Leave", IsPaid = true, AllowCarryForward = false, AllowEncashment = false, IsActive = true },
            new LeaveType { LeaveTypeId = CreateDeterministicGuid("LT_SL"), Code = "SL", Name = "Sick Leave", IsPaid = true, AllowCarryForward = false, AllowEncashment = false, IsActive = true },
            new LeaveType { LeaveTypeId = CreateDeterministicGuid("LT_EL"), Code = "EL", Name = "Earned Leave", IsPaid = true, AllowCarryForward = true, AllowEncashment = true, IsActive = true },
            new LeaveType { LeaveTypeId = CreateDeterministicGuid("LT_PL"), Code = "PL", Name = "Privilege Leave", IsPaid = true, AllowCarryForward = true, AllowEncashment = true, IsActive = true },
            new LeaveType { LeaveTypeId = CreateDeterministicGuid("LT_LWP"), Code = "LWP", Name = "Unpaid Leave (LWP)", IsPaid = false, AllowCarryForward = false, AllowEncashment = false, IsActive = true },
            new LeaveType { LeaveTypeId = CreateDeterministicGuid("LT_ML"), Code = "ML", Name = "Maternity Leave", IsPaid = true, AllowCarryForward = false, AllowEncashment = false, IsActive = true },
            new LeaveType { LeaveTypeId = CreateDeterministicGuid("LT_PLT"), Code = "PLT", Name = "Paternity Leave", IsPaid = true, AllowCarryForward = false, AllowEncashment = false, IsActive = true },
            new LeaveType { LeaveTypeId = CreateDeterministicGuid("LT_CO"), Code = "CO", Name = "Compensatory Off", IsPaid = true, AllowCarryForward = false, AllowEncashment = false, IsActive = true }
        };

        var existingCodes = (await _dbContext.LeaveTypes.Select(l => l.Code).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var lt in types)
        {
            if (!existingCodes.Contains(lt.Code))
                await _dbContext.LeaveTypes.AddAsync(lt, ct);
        }
        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task SeedSalaryComponentsAsync(DateTime now, CancellationToken ct)
    {
        var comps = new[]
        {
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_BASIC"), Code = "BASIC", Name = "Basic Salary", ComponentType = SalaryComponentType.Earning, CalculationMethod = SalaryCalculationMethod.FixedAmount, IsTaxable = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_HRA"), Code = "HRA", Name = "House Rent Allowance", ComponentType = SalaryComponentType.Earning, CalculationMethod = SalaryCalculationMethod.PercentageOfBasic, DefaultValue = 40m, IsTaxable = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_CONV"), Code = "CONV", Name = "Conveyance Allowance", ComponentType = SalaryComponentType.Earning, CalculationMethod = SalaryCalculationMethod.FixedAmount, DefaultValue = 1600m, IsTaxable = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_MED"), Code = "MED", Name = "Medical Allowance", ComponentType = SalaryComponentType.Earning, CalculationMethod = SalaryCalculationMethod.FixedAmount, DefaultValue = 1250m, IsTaxable = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_SPEC"), Code = "SPECIAL", Name = "Special Allowance", ComponentType = SalaryComponentType.Earning, CalculationMethod = SalaryCalculationMethod.FixedAmount, IsTaxable = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_OT"), Code = "OT", Name = "Overtime Pay", ComponentType = SalaryComponentType.Earning, CalculationMethod = SalaryCalculationMethod.Formula, IsTaxable = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_BONUS"), Code = "BONUS", Name = "Bonus / Incentive", ComponentType = SalaryComponentType.Earning, CalculationMethod = SalaryCalculationMethod.FixedAmount, IsTaxable = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_PF"), Code = "PF", Name = "Provident Fund (EPF)", ComponentType = SalaryComponentType.Deduction, CalculationMethod = SalaryCalculationMethod.PercentageOfBasic, IsTaxable = false, IsStatutory = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_ESI"), Code = "ESI", Name = "Employee State Insurance (ESI)", ComponentType = SalaryComponentType.Deduction, CalculationMethod = SalaryCalculationMethod.PercentageOfGross, IsTaxable = false, IsStatutory = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_PT"), Code = "PT", Name = "Professional Tax", ComponentType = SalaryComponentType.Deduction, CalculationMethod = SalaryCalculationMethod.Formula, IsTaxable = false, IsStatutory = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_TDS"), Code = "TDS", Name = "Tax Deducted at Source (TDS)", ComponentType = SalaryComponentType.Deduction, CalculationMethod = SalaryCalculationMethod.Formula, IsTaxable = false, IsStatutory = true, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_LOAN"), Code = "LOAN", Name = "Loan / Advance EMI", ComponentType = SalaryComponentType.Deduction, CalculationMethod = SalaryCalculationMethod.FixedAmount, IsTaxable = false, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true },
            new SalaryComponent { ComponentId = CreateDeterministicGuid("SC_LWP"), Code = "LWP", Name = "Unpaid Leave Deduction", ComponentType = SalaryComponentType.Deduction, CalculationMethod = SalaryCalculationMethod.Formula, IsTaxable = false, EffectiveDate = new DateTime(2025, 4, 1), IsActive = true }
        };

        var existingCodes = (await _dbContext.SalaryComponents.Select(c => c.Code).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var comp in comps)
        {
            if (!existingCodes.Contains(comp.Code))
                await _dbContext.SalaryComponents.AddAsync(comp, ct);
        }
        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task SeedStatutoryConfigurationsAsync(DateTime now, CancellationToken ct)
    {
        if (await _dbContext.StatutoryConfigurations.AnyAsync(ct))
            return;

        // Configurable India statutory templates — administrators MUST verify & update per applicable effective-date regulations.
        var templates = new[]
        {
            new StatutoryConfiguration
            {
                ConfigId = CreateDeterministicGuid("STAT_EPF_2025"),
                ConfigType = "EPF",
                StateCode = "ALL",
                VersionLabel = "EPF-Configurable-v1",
                EffectiveFrom = new DateTime(2025, 4, 1),
                EmployeeRatePercent = 12.00m,
                EmployerRatePercent = 12.00m,
                WageCeiling = 15000.00m,
                SlabsJson = "[]",
                Notes = "Configurable EPF template (12% employee/employer up to wage ceiling). Verify against current EPFO notifications.",
                IsActive = true,
                CreatedAtUtc = now
            },
            new StatutoryConfiguration
            {
                ConfigId = CreateDeterministicGuid("STAT_ESI_2025"),
                ConfigType = "ESI",
                StateCode = "ALL",
                VersionLabel = "ESI-Configurable-v1",
                EffectiveFrom = new DateTime(2025, 4, 1),
                EmployeeRatePercent = 0.75m,
                EmployerRatePercent = 3.25m,
                WageCeiling = 21000.00m,
                SlabsJson = "[]",
                Notes = "Configurable ESI template (applicable when monthly gross <= wage ceiling). Verify against current ESIC notifications.",
                IsActive = true,
                CreatedAtUtc = now
            },
            new StatutoryConfiguration
            {
                ConfigId = CreateDeterministicGuid("STAT_PT_MH_2025"),
                ConfigType = "PT",
                StateCode = "Maharashtra",
                VersionLabel = "PT-MH-Configurable-v1",
                EffectiveFrom = new DateTime(2025, 4, 1),
                EmployeeRatePercent = 0m,
                EmployerRatePercent = 0m,
                WageCeiling = 0m,
                SlabsJson = "[{\"MinGross\":0,\"MaxGross\":7500,\"FixedTax\":0},{\"MinGross\":7500.01,\"MaxGross\":10000,\"FixedTax\":175},{\"MinGross\":10000.01,\"MaxGross\":99999999,\"FixedTax\":200}]",
                Notes = "Configurable state Professional Tax slab template. Verify against current state PT Act.",
                IsActive = true,
                CreatedAtUtc = now
            },
            new StatutoryConfiguration
            {
                ConfigId = CreateDeterministicGuid("STAT_TDS_2025"),
                ConfigType = "TDS",
                StateCode = "ALL",
                VersionLabel = "TDS-Configurable-v1",
                EffectiveFrom = new DateTime(2025, 4, 1),
                EmployeeRatePercent = 0m,
                EmployerRatePercent = 0m,
                WageCeiling = 0m,
                SlabsJson = "[{\"MinAnnual\":0,\"MaxAnnual\":400000,\"RatePercent\":0},{\"MinAnnual\":400000.01,\"MaxAnnual\":800000,\"RatePercent\":5},{\"MinAnnual\":800000.01,\"MaxAnnual\":1200000,\"RatePercent\":10},{\"MinAnnual\":1200000.01,\"MaxAnnual\":1600000,\"RatePercent\":15},{\"MinAnnual\":1600000.01,\"MaxAnnual\":2000000,\"RatePercent\":20},{\"MinAnnual\":2000000.01,\"MaxAnnual\":2400000,\"RatePercent\":25},{\"MinAnnual\":2400000.01,\"MaxAnnual\":999999999,\"RatePercent\":30}]",
                Notes = "Configurable annual income tax slab template for monthly TDS estimation. Verify against current Finance Act.",
                IsActive = true,
                CreatedAtUtc = now
            }
        };

        await _dbContext.StatutoryConfigurations.AddRangeAsync(templates, ct);
        await _dbContext.SaveChangesAsync(ct);
    }

    public static IReadOnlyList<Permission> GetPermissionDefinitions()
    {
        var order = 1;
        Permission Make(string code, string name, string moduleCode, string moduleName, string actionType, string desc) =>
            new()
            {
                PermissionId = CreateDeterministicGuid(code),
                Code = code,
                Name = name,
                ModuleCode = moduleCode,
                ModuleName = moduleName,
                ActionType = actionType,
                Description = desc,
                IsModuleImplemented = true,
                DisplayOrder = order++
            };

        return
        [
            // Phase 1
            Make(PermissionCodes.DashboardView, "View Dashboard", ModuleCodes.Dashboard, "Dashboard", "View", "Access the main overview dashboard."),
            Make(PermissionCodes.UserView, "View Users", ModuleCodes.Users, "User Management", "View", "View user accounts and profiles."),
            Make(PermissionCodes.UserAdd, "Add Users", ModuleCodes.Users, "User Management", "Add", "Create new user accounts."),
            Make(PermissionCodes.UserEdit, "Edit Users", ModuleCodes.Users, "User Management", "Edit", "Modify user details and role assignments."),
            Make(PermissionCodes.UserDelete, "Delete Users", ModuleCodes.Users, "User Management", "Delete", "Delete non-protected user accounts."),
            Make(PermissionCodes.UserActivate, "Activate Users", ModuleCodes.Users, "User Management", "Activate", "Activate deactivated user accounts."),
            Make(PermissionCodes.UserDeactivate, "Deactivate Users", ModuleCodes.Users, "User Management", "Deactivate", "Deactivate user accounts."),
            Make(PermissionCodes.UserLock, "Lock Users", ModuleCodes.Users, "User Management", "Configure", "Manually lock user accounts."),
            Make(PermissionCodes.UserUnlock, "Unlock Users", ModuleCodes.Users, "User Management", "Configure", "Unlock locked user accounts."),
            Make(PermissionCodes.UserResetPassword, "Reset User Password", ModuleCodes.Users, "User Management", "Configure", "Reset passwords for other users."),

            Make(PermissionCodes.RoleView, "View Roles", ModuleCodes.Roles, "Role Management", "View", "View roles and assigned users."),
            Make(PermissionCodes.RoleAdd, "Add Roles", ModuleCodes.Roles, "Role Management", "Add", "Create custom roles."),
            Make(PermissionCodes.RoleEdit, "Edit Roles", ModuleCodes.Roles, "Role Management", "Edit", "Modify custom role details."),
            Make(PermissionCodes.RoleDelete, "Delete Roles", ModuleCodes.Roles, "Role Management", "Delete", "Delete unused custom roles."),
            Make(PermissionCodes.RoleActivate, "Activate Roles", ModuleCodes.Roles, "Role Management", "Activate", "Activate custom roles."),
            Make(PermissionCodes.RoleDeactivate, "Deactivate Roles", ModuleCodes.Roles, "Role Management", "Deactivate", "Deactivate custom roles."),

            Make(PermissionCodes.PermissionView, "View Permissions", ModuleCodes.Permissions, "Permission Management", "View", "View permission matrix and user overrides."),
            Make(PermissionCodes.PermissionAssign, "Assign Role Permissions", ModuleCodes.Permissions, "Permission Management", "Edit", "Assign permissions to roles."),
            Make(PermissionCodes.PermissionOverride, "Override User Permissions", ModuleCodes.Permissions, "Permission Management", "Configure", "Set user-specific Allow/Deny permission overrides."),

            Make(PermissionCodes.AuditView, "View Audit Logs", ModuleCodes.AuditLogs, "Audit Logs", "View", "View security and administrative audit logs."),
            Make(PermissionCodes.AuditExport, "Export Audit Logs", ModuleCodes.AuditLogs, "Audit Logs", "Export", "Export audit logs to Excel."),
            Make(PermissionCodes.LoginHistoryView, "View Login History", ModuleCodes.LoginHistory, "Login History", "View", "View authentication and session history."),
            Make(PermissionCodes.SystemView, "View System Settings", ModuleCodes.Settings, "System Settings", "View", "View application configuration and database status."),
            Make(PermissionCodes.SystemConfigure, "Configure System Settings", ModuleCodes.Settings, "System Settings", "Configure", "Modify system settings and security policies."),
            Make(PermissionCodes.SystemBackup, "System Backup", ModuleCodes.Backup, "Backup & Restore", "Export", "Create and verify database backups."),
            Make(PermissionCodes.SystemRestore, "System Restore", ModuleCodes.Backup, "Backup & Restore", "Configure", "Restore SQL Server database backups."),

            // Phase 2: Organization & Employees
            Make(PermissionCodes.CompanyView, "View Companies", ModuleCodes.Organization, "Organization", "View", "View company profiles."),
            Make(PermissionCodes.CompanyAdd, "Add Companies", ModuleCodes.Organization, "Organization", "Add", "Create companies."),
            Make(PermissionCodes.CompanyEdit, "Edit Companies", ModuleCodes.Organization, "Organization", "Edit", "Edit companies."),
            Make(PermissionCodes.BranchView, "View Branches", ModuleCodes.Organization, "Organization", "View", "View branches."),
            Make(PermissionCodes.BranchAdd, "Add Branches", ModuleCodes.Organization, "Organization", "Add", "Create branches."),
            Make(PermissionCodes.BranchEdit, "Edit Branches", ModuleCodes.Organization, "Organization", "Edit", "Edit branches."),
            Make(PermissionCodes.DepartmentView, "View Departments", ModuleCodes.Organization, "Organization", "View", "View departments."),
            Make(PermissionCodes.DepartmentAdd, "Add Departments", ModuleCodes.Organization, "Organization", "Add", "Create departments."),
            Make(PermissionCodes.DepartmentEdit, "Edit Departments", ModuleCodes.Organization, "Organization", "Edit", "Edit departments."),
            Make(PermissionCodes.DesignationView, "View Designations", ModuleCodes.Organization, "Organization", "View", "View designations."),
            Make(PermissionCodes.DesignationAdd, "Add Designations", ModuleCodes.Organization, "Organization", "Add", "Create designations."),
            Make(PermissionCodes.DesignationEdit, "Edit Designations", ModuleCodes.Organization, "Organization", "Edit", "Edit designations."),

            Make(PermissionCodes.EmployeeView, "View Employees", ModuleCodes.Employees, "Employee Management", "View", "View employee directory and profiles."),
            Make(PermissionCodes.EmployeeAdd, "Add Employees", ModuleCodes.Employees, "Employee Management", "Add", "Register new employees."),
            Make(PermissionCodes.EmployeeEdit, "Edit Employees", ModuleCodes.Employees, "Employee Management", "Edit", "Edit employees, transfers, promotions, and status."),
            Make(PermissionCodes.EmployeeDelete, "Delete Employees", ModuleCodes.Employees, "Employee Management", "Delete", "Soft-delete employee records."),
            Make(PermissionCodes.EmployeeSensitiveView, "View Sensitive Identity & Bank Data", ModuleCodes.Employees, "Employee Management", "View", "Unmask PAN, Aadhaar, and bank account numbers."),

            // Phase 3 & 4: Shifts, Holidays & Leave
            Make(PermissionCodes.ShiftView, "View Shifts", ModuleCodes.Shifts, "Shifts & Schedules", "View", "View shift definitions and assignments."),
            Make(PermissionCodes.ShiftAdd, "Add Shifts", ModuleCodes.Shifts, "Shifts & Schedules", "Add", "Create shift definitions."),
            Make(PermissionCodes.ShiftEdit, "Edit Shifts", ModuleCodes.Shifts, "Shifts & Schedules", "Edit", "Edit shift definitions."),
            Make(PermissionCodes.ShiftAssign, "Assign Shifts", ModuleCodes.Shifts, "Shifts & Schedules", "Configure", "Assign shifts to employees, departments, or branches."),

            Make(PermissionCodes.HolidayView, "View Holidays", ModuleCodes.Holidays, "Holidays & Leaves", "View", "View holiday calendars."),
            Make(PermissionCodes.HolidayManage, "Manage Holidays", ModuleCodes.Holidays, "Holidays & Leaves", "Configure", "Create and manage holiday calendars."),
            Make(PermissionCodes.LeaveView, "View Leaves", ModuleCodes.Leave, "Holidays & Leaves", "View", "View leave balances and applications."),
            Make(PermissionCodes.LeaveAdd, "Apply Leave", ModuleCodes.Leave, "Holidays & Leaves", "Add", "Submit leave applications."),
            Make(PermissionCodes.LeaveEdit, "Manage Leave Balances", ModuleCodes.Leave, "Holidays & Leaves", "Edit", "Allocate and adjust leave balances."),
            Make(PermissionCodes.LeaveApprove, "Approve Leaves", ModuleCodes.Leave, "Holidays & Leaves", "Approve", "Approve or reject leave requests."),
            Make(PermissionCodes.LeavePolicyManage, "Configure Leave Policies", ModuleCodes.Leave, "Holidays & Leaves", "Configure", "Manage leave policies and accrual rules."),

            // Phase 5: Biometric Devices
            Make(PermissionCodes.BiometricView, "View Biometric Devices", ModuleCodes.Biometric, "Biometric Devices", "View", "View biometric devices and sync logs."),
            Make(PermissionCodes.BiometricAdd, "Add Biometric Devices", ModuleCodes.Biometric, "Biometric Devices", "Add", "Register biometric devices."),
            Make(PermissionCodes.BiometricEdit, "Edit Biometric Devices", ModuleCodes.Biometric, "Biometric Devices", "Edit", "Edit biometric device configuration."),
            Make(PermissionCodes.BiometricDelete, "Delete Biometric Devices", ModuleCodes.Biometric, "Biometric Devices", "Delete", "Remove biometric devices."),
            Make(PermissionCodes.BiometricSync, "Sync Biometric Devices", ModuleCodes.Biometric, "Biometric Devices", "Configure", "Connect and synchronize biometric events."),

            // Phase 6 & 7: Attendance & Overtime
            Make(PermissionCodes.AttendanceView, "View Attendance", ModuleCodes.Attendance, "Attendance & Overtime", "View", "View daily and monthly attendance records."),
            Make(PermissionCodes.AttendanceAdd, "Record Attendance", ModuleCodes.Attendance, "Attendance & Overtime", "Add", "Record manual punches and corrections."),
            Make(PermissionCodes.AttendanceEdit, "Process Attendance", ModuleCodes.Attendance, "Attendance & Overtime", "Edit", "Recalculate daily and monthly attendance."),
            Make(PermissionCodes.AttendanceApprove, "Approve Attendance Corrections", ModuleCodes.Attendance, "Attendance & Overtime", "Approve", "Approve attendance regularization requests."),
            Make(PermissionCodes.AttendanceExport, "Export Attendance", ModuleCodes.Attendance, "Attendance & Overtime", "Export", "Export attendance reports."),
            Make(PermissionCodes.OvertimeView, "View Overtime", ModuleCodes.Overtime, "Attendance & Overtime", "View", "View overtime records."),
            Make(PermissionCodes.OvertimeApprove, "Approve Overtime", ModuleCodes.Overtime, "Attendance & Overtime", "Approve", "Approve or reject overtime claims."),

            // Phase 8 - 11: Payroll, Statutory, Loans & Payslips
            Make(PermissionCodes.PayrollView, "View Payroll", ModuleCodes.Payroll, "Payroll & Payslips", "View", "View payroll runs and salary structures."),
            Make(PermissionCodes.PayrollProcess, "Process Payroll", ModuleCodes.Payroll, "Payroll & Payslips", "Configure", "Generate monthly payroll runs."),
            Make(PermissionCodes.PayrollApprove, "Approve Payroll", ModuleCodes.Payroll, "Payroll & Payslips", "Approve", "Approve processed payroll runs."),
            Make(PermissionCodes.PayrollLock, "Lock Payroll Period", ModuleCodes.Payroll, "Payroll & Payslips", "Configure", "Lock finalized payroll runs."),
            Make(PermissionCodes.PayrollReopen, "Reopen Locked Payroll", ModuleCodes.Payroll, "Payroll & Payslips", "Configure", "Reopen locked payroll periods with audit reason."),
            Make(PermissionCodes.PayrollExport, "Export Payroll", ModuleCodes.Payroll, "Payroll & Payslips", "Export", "Export payroll and statutory registers."),
            Make(PermissionCodes.StatutoryConfigure, "Configure Statutory Rates", ModuleCodes.Payroll, "Payroll & Payslips", "Configure", "Configure India EPF, ESI, PT, and TDS versions."),

            Make(PermissionCodes.LoanView, "View Loans & Advances", ModuleCodes.Loans, "Loans & Advances", "View", "View employee loans and EMI schedules."),
            Make(PermissionCodes.LoanAdd, "Create Loans & Advances", ModuleCodes.Loans, "Loans & Advances", "Add", "Create employee loan/advance applications."),
            Make(PermissionCodes.LoanApprove, "Approve Loans", ModuleCodes.Loans, "Loans & Advances", "Approve", "Approve, disburse, and settle employee loans."),

            Make(PermissionCodes.PayslipView, "View Payslips", ModuleCodes.Payslips, "Payroll & Payslips", "View", "View and download PDF payslips."),
            Make(PermissionCodes.PayslipGenerate, "Generate Payslips", ModuleCodes.Payslips, "Payroll & Payslips", "Configure", "Generate payslips from approved payroll."),

            // Phase 12 - 14: Reports, Notifications & Backup
            Make(PermissionCodes.ReportView, "View Reports", ModuleCodes.Reports, "Reports & Analytics", "View", "View attendance, payroll, and biometric reports."),
            Make(PermissionCodes.ReportExport, "Export Reports", ModuleCodes.Reports, "Reports & Analytics", "Export", "Export reports to Excel and PDF."),
            Make(PermissionCodes.NotificationView, "View Notifications", ModuleCodes.Notifications, "Notifications", "View", "View in-app notification center."),
            Make(PermissionCodes.BackupCreate, "Create Database Backup", ModuleCodes.Backup, "Backup & Restore", "Export", "Create and verify SQL Server database backups."),
            Make(PermissionCodes.BackupRestore, "Restore Database Backup", ModuleCodes.Backup, "Backup & Restore", "Configure", "Restore SQL Server database from verified backups.")
        ];
    }

    public static Guid CreateDeterministicGuid(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"AttendancePayroll.Permission::{input.ToUpperInvariant()}"));
        var bytes = new byte[16];
        Array.Copy(hash, bytes, 16);
        return new Guid(bytes);
    }
}
