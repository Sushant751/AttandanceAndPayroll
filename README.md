# Attendance & Payroll Management System — Enterprise Edition (v2.0.0)

A complete, native **Windows Desktop Enterprise Application** built with **.NET 9, C#, WPF (Modern Fluent UI), Clean Architecture, MVVM, Entity Framework Core 9, and Microsoft SQL Server**.

---

## Completed Modules (Phases 1 – 20)

- **Phase 1 — Security, Auth & RBAC:** 4-Step In-App Setup Wizard, Protected Developer Admin, Login/Logout, BCrypt salted hashing, lockout & session timeout, User Management, Role Management, Permission Matrix + User-Level `Inherit`/`Allow`/`Deny` overrides, Dashboard, Audit Logs (with automatic secret redaction + Excel export), Login History, System Settings (Light/Dark Fluent themes).
- **Phase 2 — Organization & Employees:** Multi-company, Branches, Departments, Designations, Employee profiles with **AES-256-GCM encrypted PAN/Aadhaar/Bank Accounts** (masked unless user has `EMPLOYEE.SENSITIVE_VIEW`), Documents, Transfers, Promotions, Resignation, Termination, Rejoining, and full Employment History.
- **Phase 3 & 4 — Shifts, Holidays & Leaves:** General/Morning/Evening/Night/Rotational/Flexible/Split shifts with **overnight cross-midnight support**, effective-date assignments (Employee → Department → Branch), Holiday Calendars, Leave Types (`CL`, `SL`, `EL`, `PL`, `LWP`, `ML`, `PLT`, `CO`), concurrency-safe Leave Balances, Applications, and Approval workflows.
- **Phase 5 — Biometric Device Management:** Modular `IBiometricDevice` adapter architecture (`ZKTecoAdapter`, `HikvisionAdapter`, and clearly distinguished `SimulatedBiometricAdapter` for QA/testing), idempotent event sync (unique `IdempotencyKey` prevents duplicates), unmapped user mapping, sync logs, and `BiometricSyncBackgroundService` hosted worker.
- **Phase 6 & 7 — Attendance & Overtime Engine:** Multi-punch debounce, First IN / Last OUT, overnight shift window capture, grace periods, late/early departure, breaks, holiday/weekly-off/leave integration, missing punch detection, live workplace presence, regularization workflow, monthly summaries, and daily/holiday/shift overtime approval.
- **Phase 8 – 11 — Payroll, India Statutory, Loans & PDF Payslips:** Decimal monetary precision with consistent `AwayFromZero` rounding, pro-rata attendance & LWP deductions, overtime payouts, versioned effective-date **India Statutory Configuration** (EPF, ESI, state-specific Professional Tax slabs, TDS slabs — zero hardcoded rates), Employee Loans & Advances with automatic EMI deduction on payroll lock, Payroll Approval/Lock/Authorized Reopen, and **PDF Payslip generation** with Amount in Indian Words.
- **Phase 12 – 14 — Reports, Notifications & Backup/Restore:** Attendance, Payroll, Statutory, and Biometric reports with **Excel (`.xlsx`)** and **PDF (`.pdf`)** export; In-App Notification Center with `IEmailNotificationChannel` / `ISmsNotificationChannel` extension interfaces; verified SQL Server `BACKUP DATABASE` (`WITH CHECKSUM` + `RESTORE VERIFYONLY`) and confirmed `RESTORE DATABASE` with automatic pre-restore safety backup.

---

## Database Migrations

All database changes are applied safely and incrementally via EF Core 9 Code-First migrations (never drops existing databases):
1. `20261217000001_InitialCreate` — Phase 1 security, identity, RBAC, audit, and settings tables (9 tables).
2. `20261217000002_EnterpriseModulesPhase2To14` — Phases 2–14 organization, employee, shift, holiday, leave, biometric, attendance, overtime, payroll, statutory, loan, payslip, notification, and backup tables (44 tables).

---

## Build, Test & Install

```powershell
# Build entire solution
dotnet build AttendancePayroll.sln

# Run all 21 automated tests (Unit, Security, Authorization, E2E, Live SQL Server Migration)
dotnet test AttendancePayroll.Tests/AttendancePayroll.Tests.csproj

# Run directly in development
dotnet run --project AttendancePayroll.Desktop/AttendancePayroll.Desktop.csproj
```

### Windows Setup Installer
Double-click `Installer\AttendancePayroll-Setup-2.0.0.exe` (or run `Start-Process "D:\Attando\Installer\AttendancePayroll-Setup-2.0.0.exe"`).
- Automatically preserves existing `appsettings.json` on upgrades.
- Creates Desktop & Start Menu shortcuts and registers a Windows Add/Remove Programs uninstaller.

---

## Important Production Notes

- **Statutory Rates Verification:** Seeded EPF, ESI, PT, and TDS records are configurable starting templates. Authorized administrators must verify and update rates/slabs/effective dates in **Payroll & Loans → India Statutory Config** to match current Indian statutory notifications before finalizing production payroll.
- **Biometric Hardware SDKs:** `ZKTecoAdapter` and `HikvisionAdapter` perform live TCP reachability checks and provide clean SDK integration boundaries. For production hardware event pulling, install the respective vendor's official SDK (`zkemkeeper.dll` / PullSDK or Hikvision ISAPI/HCNetSDK) for your exact device model. `SimulatedBiometricAdapter` is clearly labeled for QA and testing only.
