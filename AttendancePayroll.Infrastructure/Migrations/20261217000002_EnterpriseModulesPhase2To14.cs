using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AttendancePayroll.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnterpriseModulesPhase2To14 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Phase 2: Organization & Employees
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[Companies]', N'U') IS NULL
CREATE TABLE [dbo].[Companies] (
    [CompanyId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyName] nvarchar(200) NOT NULL,
    [CompanyCode] nvarchar(30) NOT NULL,
    [LogoBytes] varbinary(max) NULL,
    [RegistrationNumber] nvarchar(80) NULL,
    [Pan] nvarchar(20) NULL,
    [Tan] nvarchar(20) NULL,
    [GstNumber] nvarchar(30) NULL,
    [Address] nvarchar(500) NULL,
    [State] nvarchar(100) NULL,
    [City] nvarchar(100) NULL,
    [PinCode] nvarchar(20) NULL,
    [ContactNumber] nvarchar(30) NULL,
    [Email] nvarchar(200) NULL,
    [Website] nvarchar(200) NULL,
    [FinancialYear] nvarchar(20) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [UpdatedAtUtc] datetime2 NULL,
    [CreatedBy] uniqueidentifier NULL,
    [UpdatedBy] uniqueidentifier NULL,
    [RowVersion] rowversion NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Companies_Code')
    CREATE UNIQUE INDEX [UX_Companies_Code] ON [dbo].[Companies]([CompanyCode]);

IF OBJECT_ID(N'[dbo].[Branches]', N'U') IS NULL
CREATE TABLE [dbo].[Branches] (
    [BranchId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [BranchName] nvarchar(150) NOT NULL,
    [BranchCode] nvarchar(30) NOT NULL,
    [Address] nvarchar(500) NULL,
    [State] nvarchar(100) NULL,
    [City] nvarchar(100) NULL,
    [PinCode] nvarchar(20) NULL,
    [ContactPerson] nvarchar(150) NULL,
    [ContactNumber] nvarchar(30) NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [UpdatedAtUtc] datetime2 NULL,
    [CreatedBy] uniqueidentifier NULL,
    [UpdatedBy] uniqueidentifier NULL,
    [RowVersion] rowversion NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Branches_Company_Code')
    CREATE UNIQUE INDEX [UX_Branches_Company_Code] ON [dbo].[Branches]([CompanyId], [BranchCode]);

IF OBJECT_ID(N'[dbo].[Departments]', N'U') IS NULL
CREATE TABLE [dbo].[Departments] (
    [DepartmentId] uniqueidentifier NOT NULL PRIMARY KEY,
    [BranchId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Branches]([BranchId]),
    [DepartmentName] nvarchar(150) NOT NULL,
    [DepartmentCode] nvarchar(30) NOT NULL,
    [DepartmentHeadEmployeeId] uniqueidentifier NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [UpdatedAtUtc] datetime2 NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Departments_Branch_Code')
    CREATE UNIQUE INDEX [UX_Departments_Branch_Code] ON [dbo].[Departments]([BranchId], [DepartmentCode]);

IF OBJECT_ID(N'[dbo].[Designations]', N'U') IS NULL
CREATE TABLE [dbo].[Designations] (
    [DesignationId] uniqueidentifier NOT NULL PRIMARY KEY,
    [DepartmentId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Departments]([DepartmentId]),
    [DesignationName] nvarchar(150) NOT NULL,
    [DesignationCode] nvarchar(30) NOT NULL,
    [Grade] nvarchar(30) NULL,
    [Description] nvarchar(500) NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [UpdatedAtUtc] datetime2 NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Designations_Dept_Code')
    CREATE UNIQUE INDEX [UX_Designations_Dept_Code] ON [dbo].[Designations]([DepartmentId], [DesignationCode]);

IF OBJECT_ID(N'[dbo].[Employees]', N'U') IS NULL
CREATE TABLE [dbo].[Employees] (
    [EmployeeId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeCode] nvarchar(40) NOT NULL,
    [FirstName] nvarchar(100) NOT NULL,
    [MiddleName] nvarchar(100) NULL,
    [LastName] nvarchar(100) NOT NULL,
    [ProfilePhotoBytes] varbinary(max) NULL,
    [Gender] int NOT NULL,
    [DateOfBirth] datetime2 NULL,
    [BloodGroup] nvarchar(10) NULL,
    [MaritalStatus] int NOT NULL,
    [Nationality] nvarchar(60) NULL,
    [Mobile] nvarchar(25) NOT NULL,
    [AlternateMobile] nvarchar(25) NULL,
    [Email] nvarchar(200) NOT NULL,
    [PresentAddress] nvarchar(500) NULL,
    [PermanentAddress] nvarchar(500) NULL,
    [EmergencyContactName] nvarchar(150) NULL,
    [EmergencyContactPhone] nvarchar(25) NULL,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [BranchId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Branches]([BranchId]),
    [DepartmentId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Departments]([DepartmentId]),
    [DesignationId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Designations]([DesignationId]),
    [ReportingManagerId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]),
    [UserId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Users]([UserId]) ON DELETE SET NULL,
    [BiometricDeviceUserId] nvarchar(50) NULL,
    [JoiningDate] datetime2 NOT NULL,
    [ConfirmationDate] datetime2 NULL,
    [ResignationDate] datetime2 NULL,
    [TerminationDate] datetime2 NULL,
    [RejoiningDate] datetime2 NULL,
    [EmploymentType] int NOT NULL,
    [EmploymentStatus] int NOT NULL,
    [ProbationPeriodDays] int NOT NULL,
    [WorkLocation] nvarchar(150) NULL,
    [PanEncrypted] nvarchar(300) NULL,
    [AadhaarEncrypted] nvarchar(300) NULL,
    [UanNumber] nvarchar(30) NULL,
    [EsicNumber] nvarchar(30) NULL,
    [IsDeleted] bit NOT NULL DEFAULT 0,
    [CreatedAtUtc] datetime2 NOT NULL,
    [UpdatedAtUtc] datetime2 NULL,
    [CreatedBy] uniqueidentifier NULL,
    [UpdatedBy] uniqueidentifier NULL,
    [RowVersion] rowversion NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Employees_Code')
    CREATE UNIQUE INDEX [UX_Employees_Code] ON [dbo].[Employees]([EmployeeCode]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_BiometricId')
    CREATE INDEX [IX_Employees_BiometricId] ON [dbo].[Employees]([BiometricDeviceUserId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_Org_Status')
    CREATE INDEX [IX_Employees_Org_Status] ON [dbo].[Employees]([CompanyId], [BranchId], [EmploymentStatus]);

IF OBJECT_ID(N'[dbo].[EmployeeBankAccounts]', N'U') IS NULL
CREATE TABLE [dbo].[EmployeeBankAccounts] (
    [BankAccountId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [AccountHolderName] nvarchar(150) NOT NULL,
    [BankName] nvarchar(150) NOT NULL,
    [AccountNumberEncrypted] nvarchar(300) NOT NULL,
    [AccountNumberLast4] nvarchar(10) NOT NULL,
    [IfscCode] nvarchar(20) NOT NULL,
    [BranchName] nvarchar(150) NULL,
    [IsPrimary] bit NOT NULL DEFAULT 1,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [UpdatedAtUtc] datetime2 NULL
);

IF OBJECT_ID(N'[dbo].[EmployeeDocuments]', N'U') IS NULL
CREATE TABLE [dbo].[EmployeeDocuments] (
    [DocumentId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [Category] int NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [FileName] nvarchar(255) NOT NULL,
    [ContentType] nvarchar(100) NULL,
    [FileBytes] varbinary(max) NOT NULL,
    [UploadedAtUtc] datetime2 NOT NULL,
    [UploadedBy] uniqueidentifier NULL
);

IF OBJECT_ID(N'[dbo].[EmployeeHistory]', N'U') IS NULL
CREATE TABLE [dbo].[EmployeeHistory] (
    [HistoryId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [EventType] int NOT NULL,
    [EffectiveDate] datetime2 NOT NULL,
    [FromBranchName] nvarchar(150) NULL,
    [ToBranchName] nvarchar(150) NULL,
    [FromDepartmentName] nvarchar(150) NULL,
    [ToDepartmentName] nvarchar(150) NULL,
    [FromDesignationName] nvarchar(150) NULL,
    [ToDesignationName] nvarchar(150) NULL,
    [Remarks] nvarchar(1000) NULL,
    [RecordedAtUtc] datetime2 NOT NULL,
    [RecordedBy] uniqueidentifier NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_EmployeeHistory_Emp_Date')
    CREATE INDEX [IX_EmployeeHistory_Emp_Date] ON [dbo].[EmployeeHistory]([EmployeeId], [EffectiveDate]);
");

            // Phase 3 & 4: Shifts, Holidays & Leaves
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[ShiftDefinitions]', N'U') IS NULL
CREATE TABLE [dbo].[ShiftDefinitions] (
    [ShiftId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [ShiftName] nvarchar(120) NOT NULL,
    [ShiftCode] nvarchar(30) NOT NULL,
    [ShiftType] int NOT NULL,
    [StartTime] time NOT NULL,
    [EndTime] time NOT NULL,
    [BreakStart] time NULL,
    [BreakEnd] time NULL,
    [TotalWorkingHours] decimal(5,2) NOT NULL,
    [HalfDayHours] decimal(5,2) NOT NULL,
    [GracePeriodMinutes] int NOT NULL,
    [LateThresholdMinutes] int NOT NULL,
    [EarlyDepartureThresholdMinutes] int NOT NULL,
    [IsOvernightShift] bit NOT NULL,
    [OvertimeEligible] bit NOT NULL,
    [OvertimeMinimumMinutes] int NOT NULL,
    [WeeklyOffDays] nvarchar(100) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [UpdatedAtUtc] datetime2 NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_ShiftDefinitions_Company_Code')
    CREATE UNIQUE INDEX [UX_ShiftDefinitions_Company_Code] ON [dbo].[ShiftDefinitions]([CompanyId], [ShiftCode]);

IF OBJECT_ID(N'[dbo].[ShiftAssignments]', N'U') IS NULL
CREATE TABLE [dbo].[ShiftAssignments] (
    [ShiftAssignmentId] uniqueidentifier NOT NULL PRIMARY KEY,
    [ShiftId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[ShiftDefinitions]([ShiftId]),
    [EmployeeId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [DepartmentId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Departments]([DepartmentId]),
    [BranchId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Branches]([BranchId]),
    [EffectiveFrom] datetime2 NOT NULL,
    [EffectiveTo] datetime2 NULL,
    [ApprovalStatus] int NOT NULL,
    [ApprovedBy] uniqueidentifier NULL,
    [Remarks] nvarchar(500) NULL,
    [CreatedAtUtc] datetime2 NOT NULL,
    [CreatedBy] uniqueidentifier NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ShiftAssignments_Emp_From')
    CREATE INDEX [IX_ShiftAssignments_Emp_From] ON [dbo].[ShiftAssignments]([EmployeeId], [EffectiveFrom]);

IF OBJECT_ID(N'[dbo].[ShiftRotations]', N'U') IS NULL
CREATE TABLE [dbo].[ShiftRotations] (
    [ShiftRotationId] uniqueidentifier NOT NULL PRIMARY KEY,
    [RotationName] nvarchar(150) NOT NULL,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [CycleDays] int NOT NULL,
    [ShiftSequenceJson] nvarchar(max) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL
);

IF OBJECT_ID(N'[dbo].[HolidayCalendars]', N'U') IS NULL
CREATE TABLE [dbo].[HolidayCalendars] (
    [HolidayCalendarId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [BranchId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Branches]([BranchId]),
    [CalendarName] nvarchar(150) NOT NULL,
    [Year] int NOT NULL,
    [WeeklyOffDays] nvarchar(100) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL
);

IF OBJECT_ID(N'[dbo].[Holidays]', N'U') IS NULL
CREATE TABLE [dbo].[Holidays] (
    [HolidayId] uniqueidentifier NOT NULL PRIMARY KEY,
    [HolidayCalendarId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[HolidayCalendars]([HolidayCalendarId]) ON DELETE CASCADE,
    [Name] nvarchar(150) NOT NULL,
    [HolidayDate] datetime2 NOT NULL,
    [HolidayType] int NOT NULL,
    [IsOptional] bit NOT NULL,
    [Description] nvarchar(500) NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Holidays_Cal_Date')
    CREATE INDEX [IX_Holidays_Cal_Date] ON [dbo].[Holidays]([HolidayCalendarId], [HolidayDate]);

IF OBJECT_ID(N'[dbo].[LeaveTypes]', N'U') IS NULL
CREATE TABLE [dbo].[LeaveTypes] (
    [LeaveTypeId] uniqueidentifier NOT NULL PRIMARY KEY,
    [Code] nvarchar(20) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [IsPaid] bit NOT NULL,
    [AllowCarryForward] bit NOT NULL,
    [AllowEncashment] bit NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_LeaveTypes_Code')
    CREATE UNIQUE INDEX [UX_LeaveTypes_Code] ON [dbo].[LeaveTypes]([Code]);

IF OBJECT_ID(N'[dbo].[LeavePolicies]', N'U') IS NULL
CREATE TABLE [dbo].[LeavePolicies] (
    [LeavePolicyId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [LeaveTypeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[LeaveTypes]([LeaveTypeId]),
    [AnnualAllocationDays] decimal(6,2) NOT NULL,
    [MonthlyAccrualDays] decimal(6,2) NOT NULL,
    [MaxCarryForwardDays] decimal(6,2) NOT NULL,
    [MaxEncashmentDays] decimal(6,2) NOT NULL,
    [RequireManagerApproval] bit NOT NULL,
    [RequireHrApproval] bit NOT NULL,
    [EffectiveYear] int NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1
);

IF OBJECT_ID(N'[dbo].[LeaveBalances]', N'U') IS NULL
CREATE TABLE [dbo].[LeaveBalances] (
    [LeaveBalanceId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [LeaveTypeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[LeaveTypes]([LeaveTypeId]),
    [Year] int NOT NULL,
    [OpeningBalance] decimal(6,2) NOT NULL,
    [AccruedDays] decimal(6,2) NOT NULL,
    [UsedDays] decimal(6,2) NOT NULL,
    [EncashedDays] decimal(6,2) NOT NULL,
    [PendingDays] decimal(6,2) NOT NULL,
    [UpdatedAtUtc] datetime2 NOT NULL,
    [RowVersion] rowversion NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_LeaveBalances_Emp_Type_Year')
    CREATE UNIQUE INDEX [UX_LeaveBalances_Emp_Type_Year] ON [dbo].[LeaveBalances]([EmployeeId], [LeaveTypeId], [Year]);

IF OBJECT_ID(N'[dbo].[LeaveApplications]', N'U') IS NULL
CREATE TABLE [dbo].[LeaveApplications] (
    [LeaveApplicationId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [LeaveTypeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[LeaveTypes]([LeaveTypeId]),
    [FromDate] datetime2 NOT NULL,
    [ToDate] datetime2 NOT NULL,
    [TotalDays] decimal(6,2) NOT NULL,
    [IsHalfDay] bit NOT NULL,
    [Reason] nvarchar(1000) NOT NULL,
    [Status] int NOT NULL,
    [ManagerApprovedBy] uniqueidentifier NULL,
    [ManagerApprovedAtUtc] datetime2 NULL,
    [HrApprovedBy] uniqueidentifier NULL,
    [HrApprovedAtUtc] datetime2 NULL,
    [ApproverRemarks] nvarchar(500) NULL,
    [AppliedAtUtc] datetime2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_LeaveApplications_Emp_Dates')
    CREATE INDEX [IX_LeaveApplications_Emp_Dates] ON [dbo].[LeaveApplications]([EmployeeId], [FromDate], [ToDate]);

IF OBJECT_ID(N'[dbo].[LeaveTransactions]', N'U') IS NULL
CREATE TABLE [dbo].[LeaveTransactions] (
    [LeaveTransactionId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [LeaveTypeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[LeaveTypes]([LeaveTypeId]),
    [LeaveApplicationId] uniqueidentifier NULL,
    [TransactionType] nvarchar(50) NOT NULL,
    [DaysDelta] decimal(6,2) NOT NULL,
    [BalanceAfter] decimal(6,2) NOT NULL,
    [Remarks] nvarchar(500) NOT NULL,
    [CreatedAtUtc] datetime2 NOT NULL,
    [CreatedBy] uniqueidentifier NULL
);
");

            // Phase 5, 6 & 7: Biometric, Attendance & Overtime
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[BiometricDevices]', N'U') IS NULL
CREATE TABLE [dbo].[BiometricDevices] (
    [DeviceId] uniqueidentifier NOT NULL PRIMARY KEY,
    [DeviceName] nvarchar(150) NOT NULL,
    [Manufacturer] nvarchar(80) NOT NULL,
    [Model] nvarchar(80) NOT NULL,
    [SerialNumber] nvarchar(100) NOT NULL,
    [IpAddress] nvarchar(64) NOT NULL,
    [Port] int NOT NULL,
    [ConnectionType] int NOT NULL,
    [CredentialEncrypted] nvarchar(300) NULL,
    [BranchId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Branches]([BranchId]),
    [Location] nvarchar(200) NULL,
    [Status] int NOT NULL,
    [LastSyncAtUtc] datetime2 NULL,
    [SyncIntervalMinutes] int NOT NULL,
    [IsEnabled] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [UpdatedAtUtc] datetime2 NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_BiometricDevices_Serial')
    CREATE UNIQUE INDEX [UX_BiometricDevices_Serial] ON [dbo].[BiometricDevices]([SerialNumber]);

IF OBJECT_ID(N'[dbo].[BiometricDeviceUsers]', N'U') IS NULL
CREATE TABLE [dbo].[BiometricDeviceUsers] (
    [DeviceUserRecordId] uniqueidentifier NOT NULL PRIMARY KEY,
    [DeviceId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[BiometricDevices]([DeviceId]) ON DELETE CASCADE,
    [DeviceUserId] nvarchar(50) NOT NULL,
    [DeviceUserName] nvarchar(150) NULL,
    [MappedEmployeeId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE SET NULL,
    [LastSeenAtUtc] datetime2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_BiometricDeviceUsers_Dev_User')
    CREATE UNIQUE INDEX [UX_BiometricDeviceUsers_Dev_User] ON [dbo].[BiometricDeviceUsers]([DeviceId], [DeviceUserId]);

IF OBJECT_ID(N'[dbo].[BiometricAttendanceLogs]', N'U') IS NULL
CREATE TABLE [dbo].[BiometricAttendanceLogs] (
    [RawLogId] uniqueidentifier NOT NULL PRIMARY KEY,
    [DeviceId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[BiometricDevices]([DeviceId]) ON DELETE CASCADE,
    [DeviceUserId] nvarchar(50) NOT NULL,
    [EmployeeId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE SET NULL,
    [PunchTimeUtc] datetime2 NOT NULL,
    [VerifyMode] nvarchar(40) NOT NULL,
    [RawDirection] nvarchar(20) NULL,
    [IdempotencyKey] nvarchar(160) NOT NULL,
    [IsProcessed] bit NOT NULL,
    [IsDuplicate] bit NOT NULL,
    [ProcessingError] nvarchar(500) NULL,
    [ReceivedAtUtc] datetime2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_BiometricAttendanceLogs_Idempotency')
    CREATE UNIQUE INDEX [UX_BiometricAttendanceLogs_Idempotency] ON [dbo].[BiometricAttendanceLogs]([IdempotencyKey]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_BiometricAttendanceLogs_PunchTime')
    CREATE INDEX [IX_BiometricAttendanceLogs_PunchTime] ON [dbo].[BiometricAttendanceLogs]([PunchTimeUtc]);

IF OBJECT_ID(N'[dbo].[BiometricSyncLogs]', N'U') IS NULL
CREATE TABLE [dbo].[BiometricSyncLogs] (
    [SyncLogId] uniqueidentifier NOT NULL PRIMARY KEY,
    [DeviceId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[BiometricDevices]([DeviceId]) ON DELETE CASCADE,
    [StartedAtUtc] datetime2 NOT NULL,
    [CompletedAtUtc] datetime2 NULL,
    [Succeeded] bit NOT NULL,
    [EventsFetched] int NOT NULL,
    [EventsProcessed] int NOT NULL,
    [DuplicatesSkipped] int NOT NULL,
    [UnmappedUsersCount] int NOT NULL,
    [ErrorMessage] nvarchar(1000) NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_BiometricSyncLogs_StartedAt')
    CREATE INDEX [IX_BiometricSyncLogs_StartedAt] ON [dbo].[BiometricSyncLogs]([StartedAtUtc]);

IF OBJECT_ID(N'[dbo].[AttendancePolicies]', N'U') IS NULL
CREATE TABLE [dbo].[AttendancePolicies] (
    [AttendancePolicyId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [PolicyName] nvarchar(150) NOT NULL,
    [MinPunchGapMinutes] int NOT NULL,
    [MinHoursForFullDay] decimal(5,2) NOT NULL,
    [MinHoursForHalfDay] decimal(5,2) NOT NULL,
    [DeductBreakDuration] bit NOT NULL,
    [AllowManualEntry] bit NOT NULL,
    [DailyOvertimeRateMultiplier] decimal(5,2) NOT NULL,
    [HolidayOvertimeRateMultiplier] decimal(5,2) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1
);

IF OBJECT_ID(N'[dbo].[AttendancePunches]', N'U') IS NULL
CREATE TABLE [dbo].[AttendancePunches] (
    [PunchId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [PunchTimeUtc] datetime2 NOT NULL,
    [Source] int NOT NULL,
    [DeviceId] uniqueidentifier NULL,
    [RawBiometricLogId] uniqueidentifier NULL,
    [DirectionHint] nvarchar(20) NULL,
    [Remarks] nvarchar(500) NULL,
    [CreatedAtUtc] datetime2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendancePunches_Emp_Time')
    CREATE INDEX [IX_AttendancePunches_Emp_Time] ON [dbo].[AttendancePunches]([EmployeeId], [PunchTimeUtc]);

IF OBJECT_ID(N'[dbo].[AttendanceRecords]', N'U') IS NULL
CREATE TABLE [dbo].[AttendanceRecords] (
    [AttendanceRecordId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [AttendanceDate] datetime2 NOT NULL,
    [ShiftId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[ShiftDefinitions]([ShiftId]) ON DELETE SET NULL,
    [FirstInUtc] datetime2 NULL,
    [LastOutUtc] datetime2 NULL,
    [PunchCount] int NOT NULL,
    [TotalWorkedHours] decimal(6,2) NOT NULL,
    [BreakHours] decimal(6,2) NOT NULL,
    [NetWorkedHours] decimal(6,2) NOT NULL,
    [LateMinutes] int NOT NULL,
    [EarlyDepartureMinutes] int NOT NULL,
    [OvertimeHours] decimal(6,2) NOT NULL,
    [Status] int NOT NULL,
    [IsMissingPunch] bit NOT NULL,
    [IsCurrentlyInWorkplace] bit NOT NULL,
    [Remarks] nvarchar(500) NULL,
    [CalculatedAtUtc] datetime2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_AttendanceRecords_Emp_Date')
    CREATE UNIQUE INDEX [UX_AttendanceRecords_Emp_Date] ON [dbo].[AttendanceRecords]([EmployeeId], [AttendanceDate]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_Date')
    CREATE INDEX [IX_AttendanceRecords_Date] ON [dbo].[AttendanceRecords]([AttendanceDate]);

IF OBJECT_ID(N'[dbo].[AttendanceCorrections]', N'U') IS NULL
CREATE TABLE [dbo].[AttendanceCorrections] (
    [CorrectionId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [AttendanceDate] datetime2 NOT NULL,
    [RequestedInUtc] datetime2 NULL,
    [RequestedOutUtc] datetime2 NULL,
    [RequestedStatus] int NULL,
    [Reason] nvarchar(1000) NOT NULL,
    [ApprovalStatus] int NOT NULL,
    [ApprovedBy] uniqueidentifier NULL,
    [ApprovedAtUtc] datetime2 NULL,
    [ApproverRemarks] nvarchar(500) NULL,
    [RequestedAtUtc] datetime2 NOT NULL
);

IF OBJECT_ID(N'[dbo].[AttendanceSummaries]', N'U') IS NULL
CREATE TABLE [dbo].[AttendanceSummaries] (
    [SummaryId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [Year] int NOT NULL,
    [Month] int NOT NULL,
    [TotalDaysInMonth] int NOT NULL,
    [PresentDays] decimal(5,2) NOT NULL,
    [HalfDays] decimal(5,2) NOT NULL,
    [AbsentDays] decimal(5,2) NOT NULL,
    [PaidLeaveDays] decimal(5,2) NOT NULL,
    [UnpaidLeaveDays] decimal(5,2) NOT NULL,
    [HolidayDays] decimal(5,2) NOT NULL,
    [WeeklyOffDays] decimal(5,2) NOT NULL,
    [PayableDays] decimal(5,2) NOT NULL,
    [TotalOvertimeHours] decimal(7,2) NOT NULL,
    [LateCount] int NOT NULL,
    [MissingPunchCount] int NOT NULL,
    [GeneratedAtUtc] datetime2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_AttendanceSummaries_Emp_YM')
    CREATE UNIQUE INDEX [UX_AttendanceSummaries_Emp_YM] ON [dbo].[AttendanceSummaries]([EmployeeId], [Year], [Month]);

IF OBJECT_ID(N'[dbo].[OvertimeRecords]', N'U') IS NULL
CREATE TABLE [dbo].[OvertimeRecords] (
    [OvertimeId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [OvertimeDate] datetime2 NOT NULL,
    [OvertimeType] int NOT NULL,
    [Hours] decimal(6,2) NOT NULL,
    [RateMultiplier] decimal(5,2) NOT NULL,
    [CalculatedAmount] decimal(18,2) NOT NULL,
    [ApprovalStatus] int NOT NULL,
    [ApprovedBy] uniqueidentifier NULL,
    [ApprovedAtUtc] datetime2 NULL,
    [Remarks] nvarchar(500) NULL,
    [CreatedAtUtc] datetime2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_OvertimeRecords_Emp_Date')
    CREATE INDEX [IX_OvertimeRecords_Emp_Date] ON [dbo].[OvertimeRecords]([EmployeeId], [OvertimeDate]);
");

            // Phase 8 - 14: Payroll, Statutory, Loans, Payslips, Notifications & Backup
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[SalaryComponents]', N'U') IS NULL
CREATE TABLE [dbo].[SalaryComponents] (
    [ComponentId] uniqueidentifier NOT NULL PRIMARY KEY,
    [Code] nvarchar(30) NOT NULL,
    [Name] nvarchar(120) NOT NULL,
    [ComponentType] int NOT NULL,
    [CalculationMethod] int NOT NULL,
    [DefaultValue] decimal(18,2) NOT NULL,
    [FormulaExpression] nvarchar(300) NULL,
    [IsTaxable] bit NOT NULL,
    [IsStatutory] bit NOT NULL,
    [EffectiveDate] datetime2 NOT NULL,
    [IsActive] bit NOT NULL DEFAULT 1
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_SalaryComponents_Code')
    CREATE UNIQUE INDEX [UX_SalaryComponents_Code] ON [dbo].[SalaryComponents]([Code]);

IF OBJECT_ID(N'[dbo].[SalaryStructures]', N'U') IS NULL
CREATE TABLE [dbo].[SalaryStructures] (
    [StructureId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [StructureName] nvarchar(150) NOT NULL,
    [Grade] nvarchar(40) NULL,
    [Description] nvarchar(500) NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL
);

IF OBJECT_ID(N'[dbo].[SalaryStructureItems]', N'U') IS NULL
CREATE TABLE [dbo].[SalaryStructureItems] (
    [ItemId] uniqueidentifier NOT NULL PRIMARY KEY,
    [StructureId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[SalaryStructures]([StructureId]) ON DELETE CASCADE,
    [ComponentId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[SalaryComponents]([ComponentId]),
    [CalculationMethod] int NOT NULL,
    [Value] decimal(18,2) NOT NULL
);

IF OBJECT_ID(N'[dbo].[EmployeeSalaryAssignments]', N'U') IS NULL
CREATE TABLE [dbo].[EmployeeSalaryAssignments] (
    [AssignmentId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [StructureId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[SalaryStructures]([StructureId]) ON DELETE SET NULL,
    [SalaryGrade] nvarchar(40) NULL,
    [EffectiveFrom] datetime2 NOT NULL,
    [EffectiveTo] datetime2 NULL,
    [BasicSalary] decimal(18,2) NOT NULL,
    [HraAmount] decimal(18,2) NOT NULL,
    [ConveyanceAmount] decimal(18,2) NOT NULL,
    [MedicalAllowance] decimal(18,2) NOT NULL,
    [SpecialAllowance] decimal(18,2) NOT NULL,
    [OtherAllowances] decimal(18,2) NOT NULL,
    [MonthlyCtc] decimal(18,2) NOT NULL,
    [MonthlyGross] decimal(18,2) NOT NULL,
    [IsPfApplicable] bit NOT NULL,
    [IsEsiApplicable] bit NOT NULL,
    [IsPtApplicable] bit NOT NULL,
    [StateForPt] nvarchar(80) NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [CreatedBy] uniqueidentifier NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_EmpSalary_Emp_From')
    CREATE INDEX [IX_EmpSalary_Emp_From] ON [dbo].[EmployeeSalaryAssignments]([EmployeeId], [EffectiveFrom]);

IF OBJECT_ID(N'[dbo].[StatutoryConfigurations]', N'U') IS NULL
CREATE TABLE [dbo].[StatutoryConfigurations] (
    [ConfigId] uniqueidentifier NOT NULL PRIMARY KEY,
    [ConfigType] nvarchar(30) NOT NULL,
    [StateCode] nvarchar(80) NOT NULL,
    [VersionLabel] nvarchar(40) NOT NULL,
    [EffectiveFrom] datetime2 NOT NULL,
    [EffectiveTo] datetime2 NULL,
    [EmployeeRatePercent] decimal(6,3) NOT NULL,
    [EmployerRatePercent] decimal(6,3) NOT NULL,
    [WageCeiling] decimal(18,2) NOT NULL,
    [SlabsJson] nvarchar(max) NOT NULL,
    [Notes] nvarchar(1000) NULL,
    [IsActive] bit NOT NULL DEFAULT 1,
    [CreatedAtUtc] datetime2 NOT NULL,
    [CreatedBy] uniqueidentifier NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Statutory_Type_State_From')
    CREATE INDEX [IX_Statutory_Type_State_From] ON [dbo].[StatutoryConfigurations]([ConfigType], [StateCode], [EffectiveFrom]);

IF OBJECT_ID(N'[dbo].[PayrollPeriods]', N'U') IS NULL
CREATE TABLE [dbo].[PayrollPeriods] (
    [PeriodId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [Year] int NOT NULL,
    [Month] int NOT NULL,
    [StartDate] datetime2 NOT NULL,
    [EndDate] datetime2 NOT NULL,
    [IsLocked] bit NOT NULL,
    [LockedAtUtc] datetime2 NULL,
    [LockedBy] uniqueidentifier NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_PayrollPeriods_Comp_YM')
    CREATE UNIQUE INDEX [UX_PayrollPeriods_Comp_YM] ON [dbo].[PayrollPeriods]([CompanyId], [Year], [Month]);

IF OBJECT_ID(N'[dbo].[PayrollRuns]', N'U') IS NULL
CREATE TABLE [dbo].[PayrollRuns] (
    [PayrollRunId] uniqueidentifier NOT NULL PRIMARY KEY,
    [CompanyId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Companies]([CompanyId]),
    [BranchId] uniqueidentifier NULL FOREIGN KEY REFERENCES [dbo].[Branches]([BranchId]),
    [Year] int NOT NULL,
    [Month] int NOT NULL,
    [Status] int NOT NULL,
    [TotalEmployees] int NOT NULL,
    [TotalGross] decimal(18,2) NOT NULL,
    [TotalDeductions] decimal(18,2) NOT NULL,
    [TotalNetPay] decimal(18,2) NOT NULL,
    [ProcessedAtUtc] datetime2 NOT NULL,
    [ProcessedBy] uniqueidentifier NULL,
    [ApprovedAtUtc] datetime2 NULL,
    [ApprovedBy] uniqueidentifier NULL,
    [LockedAtUtc] datetime2 NULL,
    [LockedBy] uniqueidentifier NULL,
    [ReopenReason] nvarchar(500) NULL,
    [RowVersion] rowversion NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_PayrollRuns_Comp_YM')
    CREATE INDEX [IX_PayrollRuns_Comp_YM] ON [dbo].[PayrollRuns]([CompanyId], [Year], [Month]);

IF OBJECT_ID(N'[dbo].[PayrollDetails]', N'U') IS NULL
CREATE TABLE [dbo].[PayrollDetails] (
    [PayrollDetailId] uniqueidentifier NOT NULL PRIMARY KEY,
    [PayrollRunId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[PayrollRuns]([PayrollRunId]) ON DELETE CASCADE,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]),
    [WorkingDays] decimal(5,2) NOT NULL,
    [PayableDays] decimal(5,2) NOT NULL,
    [UnpaidDays] decimal(5,2) NOT NULL,
    [OvertimeHours] decimal(6,2) NOT NULL,
    [OvertimeAmount] decimal(18,2) NOT NULL,
    [BonusAmount] decimal(18,2) NOT NULL,
    [ArrearsAmount] decimal(18,2) NOT NULL,
    [GrossEarnings] decimal(18,2) NOT NULL,
    [PfEmployee] decimal(18,2) NOT NULL,
    [PfEmployer] decimal(18,2) NOT NULL,
    [EsiEmployee] decimal(18,2) NOT NULL,
    [EsiEmployer] decimal(18,2) NOT NULL,
    [ProfessionalTax] decimal(18,2) NOT NULL,
    [TdsAmount] decimal(18,2) NOT NULL,
    [LoanDeduction] decimal(18,2) NOT NULL,
    [UnpaidLeaveDeduction] decimal(18,2) NOT NULL,
    [OtherDeductions] decimal(18,2) NOT NULL,
    [TotalDeductions] decimal(18,2) NOT NULL,
    [NetSalary] decimal(18,2) NOT NULL
);

IF OBJECT_ID(N'[dbo].[PayrollEarnings]', N'U') IS NULL
CREATE TABLE [dbo].[PayrollEarnings] (
    [PayrollEarningId] uniqueidentifier NOT NULL PRIMARY KEY,
    [PayrollDetailId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[PayrollDetails]([PayrollDetailId]) ON DELETE CASCADE,
    [ComponentCode] nvarchar(30) NOT NULL,
    [ComponentName] nvarchar(120) NOT NULL,
    [Amount] decimal(18,2) NOT NULL
);

IF OBJECT_ID(N'[dbo].[PayrollDeductions]', N'U') IS NULL
CREATE TABLE [dbo].[PayrollDeductions] (
    [PayrollDeductionId] uniqueidentifier NOT NULL PRIMARY KEY,
    [PayrollDetailId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[PayrollDetails]([PayrollDetailId]) ON DELETE CASCADE,
    [ComponentCode] nvarchar(30) NOT NULL,
    [ComponentName] nvarchar(120) NOT NULL,
    [Amount] decimal(18,2) NOT NULL
);

IF OBJECT_ID(N'[dbo].[Payslips]', N'U') IS NULL
CREATE TABLE [dbo].[Payslips] (
    [PayslipId] uniqueidentifier NOT NULL PRIMARY KEY,
    [PayrollDetailId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[PayrollDetails]([PayrollDetailId]) ON DELETE CASCADE,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]),
    [Year] int NOT NULL,
    [Month] int NOT NULL,
    [PayslipNumber] nvarchar(60) NOT NULL,
    [GrossSalary] decimal(18,2) NOT NULL,
    [TotalDeductions] decimal(18,2) NOT NULL,
    [NetSalary] decimal(18,2) NOT NULL,
    [AmountInWords] nvarchar(500) NOT NULL,
    [GeneratedAtUtc] datetime2 NOT NULL,
    [GeneratedBy] uniqueidentifier NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Payslips_Number')
    CREATE UNIQUE INDEX [UX_Payslips_Number] ON [dbo].[Payslips]([PayslipNumber]);

IF OBJECT_ID(N'[dbo].[EmployeeLoans]', N'U') IS NULL
CREATE TABLE [dbo].[EmployeeLoans] (
    [LoanId] uniqueidentifier NOT NULL PRIMARY KEY,
    [EmployeeId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[Employees]([EmployeeId]) ON DELETE CASCADE,
    [LoanType] int NOT NULL,
    [PrincipalAmount] decimal(18,2) NOT NULL,
    [AnnualInterestRatePercent] decimal(6,2) NOT NULL,
    [TenureMonths] int NOT NULL,
    [MonthlyEmi] decimal(18,2) NOT NULL,
    [TotalPayable] decimal(18,2) NOT NULL,
    [OutstandingBalance] decimal(18,2) NOT NULL,
    [ApplicationDate] datetime2 NOT NULL,
    [DisbursedDate] datetime2 NULL,
    [ClosedDate] datetime2 NULL,
    [Status] int NOT NULL,
    [ApprovedBy] uniqueidentifier NULL,
    [Remarks] nvarchar(500) NULL,
    [CreatedAtUtc] datetime2 NOT NULL
);

IF OBJECT_ID(N'[dbo].[LoanTransactions]', N'U') IS NULL
CREATE TABLE [dbo].[LoanTransactions] (
    [LoanTransactionId] uniqueidentifier NOT NULL PRIMARY KEY,
    [LoanId] uniqueidentifier NOT NULL FOREIGN KEY REFERENCES [dbo].[EmployeeLoans]([LoanId]) ON DELETE CASCADE,
    [TransactionType] nvarchar(50) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [BalanceAfter] decimal(18,2) NOT NULL,
    [PayrollRunId] uniqueidentifier NULL,
    [TransactionDateUtc] datetime2 NOT NULL,
    [Remarks] nvarchar(500) NULL
);

IF OBJECT_ID(N'[dbo].[Notifications]', N'U') IS NULL
CREATE TABLE [dbo].[Notifications] (
    [NotificationId] uniqueidentifier NOT NULL PRIMARY KEY,
    [TargetUserId] uniqueidentifier NULL,
    [Category] int NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [Message] nvarchar(1500) NOT NULL,
    [IsRead] bit NOT NULL DEFAULT 0,
    [CreatedAtUtc] datetime2 NOT NULL,
    [ReadAtUtc] datetime2 NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Notifications_User_Read')
    CREATE INDEX [IX_Notifications_User_Read] ON [dbo].[Notifications]([TargetUserId], [IsRead], [CreatedAtUtc]);

IF OBJECT_ID(N'[dbo].[BackupHistory]', N'U') IS NULL
CREATE TABLE [dbo].[BackupHistory] (
    [BackupId] uniqueidentifier NOT NULL PRIMARY KEY,
    [DatabaseName] nvarchar(128) NOT NULL,
    [BackupFilePath] nvarchar(500) NOT NULL,
    [FileSizeBytes] bigint NOT NULL,
    [Status] int NOT NULL,
    [IsVerified] bit NOT NULL,
    [Remarks] nvarchar(1000) NULL,
    [CreatedAtUtc] datetime2 NOT NULL,
    [CreatedBy] uniqueidentifier NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_BackupHistory_Created')
    CREATE INDEX [IX_BackupHistory_Created] ON [dbo].[BackupHistory]([CreatedAtUtc]);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            var tables = new[]
            {
                "BackupHistory", "Notifications", "LoanTransactions", "EmployeeLoans",
                "Payslips", "PayrollDeductions", "PayrollEarnings", "PayrollDetails", "PayrollRuns", "PayrollPeriods",
                "StatutoryConfigurations", "EmployeeSalaryAssignments", "SalaryStructureItems", "SalaryStructures", "SalaryComponents",
                "OvertimeRecords", "AttendanceSummaries", "AttendanceCorrections", "AttendanceRecords", "AttendancePunches", "AttendancePolicies",
                "BiometricSyncLogs", "BiometricAttendanceLogs", "BiometricDeviceUsers", "BiometricDevices",
                "LeaveTransactions", "LeaveApplications", "LeaveBalances", "LeavePolicies", "LeaveTypes",
                "Holidays", "HolidayCalendars", "ShiftRotations", "ShiftAssignments", "ShiftDefinitions",
                "EmployeeHistory", "EmployeeDocuments", "EmployeeBankAccounts", "Employees", "Designations", "Departments", "Branches", "Companies"
            };

            foreach (var table in tables)
            {
                migrationBuilder.Sql($"IF OBJECT_ID(N'[dbo].[{table}]', N'U') IS NOT NULL DROP TABLE [dbo].[{table}];");
            }
        }
    }
}
