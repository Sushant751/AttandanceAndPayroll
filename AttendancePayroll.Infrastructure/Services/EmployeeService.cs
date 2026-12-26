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

public sealed class EmployeeService : IEmployeeService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IPermissionService _permissions;
    private readonly ISensitiveDataProtector _protector;
    private readonly IAuditLogService _audit;

    public EmployeeService(
        AttendancePayrollDbContext db,
        IPermissionService permissions,
        ISensitiveDataProtector protector,
        IAuditLogService audit)
    {
        _db = db;
        _permissions = permissions;
        _protector = protector;
        _audit = audit;
    }

    public async Task<PagedResult<EmployeeListItemDto>> GetEmployeesAsync(
        Guid actingUserId, string? search = null, Guid? branchId = null, Guid? departmentId = null,
        EmploymentStatus? status = null, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        var canReadAll = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.EmployeeView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.AttendanceEdit)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LeaveApprove)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayrollView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.ShiftView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LoanView);

        var canReadSelfOnly = !canReadAll && (
            await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.AttendanceView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LeaveView));

        if (!canReadAll && !canReadSelfOnly)
            throw new UnauthorizedOperationException("Access denied. Missing permission to view employees.", PermissionCodes.EmployeeView);

        var companyScope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);

        var q = _db.Employees.AsNoTracking()
            .Include(e => e.Company)
            .Include(e => e.Branch)
            .Include(e => e.Department)
            .Include(e => e.Designation)
            .Where(e => !e.IsDeleted);

        if (companyScope.HasValue)
            q = q.Where(e => e.CompanyId == companyScope.Value);

        if (canReadSelfOnly)
            q = q.Where(e => e.UserId == actingUserId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            q = q.Where(e =>
                e.EmployeeCode.ToLower().Contains(term) ||
                e.FirstName.ToLower().Contains(term) ||
                e.LastName.ToLower().Contains(term) ||
                e.Email.ToLower().Contains(term) ||
                e.Mobile.ToLower().Contains(term));
        }

        if (branchId.HasValue && branchId.Value != Guid.Empty)
            q = q.Where(e => e.BranchId == branchId.Value);
        if (departmentId.HasValue && departmentId.Value != Guid.Empty)
            q = q.Where(e => e.DepartmentId == departmentId.Value);
        if (status.HasValue)
            q = q.Where(e => e.EmploymentStatus == status.Value);

        var total = await q.CountAsync(ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 5, 200);

        var rows = await q.OrderBy(e => e.EmployeeCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = rows.Select(e => new EmployeeListItemDto(
            e.EmployeeId, e.EmployeeCode, e.FullName, e.Email, e.Mobile,
            e.CompanyId, e.Company.CompanyName, e.BranchId, e.Branch.BranchName,
            e.DepartmentId, e.Department.DepartmentName, e.DesignationId, e.Designation.DesignationName,
            e.JoiningDate, e.EmploymentType, e.EmploymentStatus, e.BiometricDeviceUserId, e.UserId)).ToList();

        return new PagedResult<EmployeeListItemDto>(items, total, page, pageSize);
    }

    public async Task<EmployeeProfileDto> GetProfileAsync(Guid actingUserId, Guid employeeId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.EmployeeView, ct);
        var canSeeSensitive = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.EmployeeSensitiveView);

        var emp = await _db.Employees.AsNoTracking()
            .Include(e => e.BankAccounts)
            .Include(e => e.Documents)
            .Include(e => e.Histories)
            .FirstOrDefaultAsync(e => e.EmployeeId == employeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), employeeId);

        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, emp.CompanyId, ct);

        return MapProfile(emp, canSeeSensitive);
    }

    public async Task<EmployeeProfileDto> SaveEmployeeAsync(Guid actingUserId, SaveEmployeeRequestDto request, CancellationToken ct = default)
    {
        var isNew = !request.EmployeeId.HasValue || request.EmployeeId.Value == Guid.Empty;
        await _permissions.EnsurePermissionAsync(actingUserId, isNew ? PermissionCodes.EmployeeAdd : PermissionCodes.EmployeeEdit, ct);
        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, request.CompanyId, ct);

        if (string.IsNullOrWhiteSpace(request.EmployeeCode) || string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            throw new ValidationException("Employee Code, First Name, and Last Name are required.");

        var code = request.EmployeeCode.Trim().ToUpperInvariant();
        Employee emp;
        if (isNew)
        {
            if (await _db.Employees.AnyAsync(e => e.EmployeeCode == code, ct))
                throw new ValidationException($"Employee code '{code}' already exists.");

            emp = new Employee
            {
                EmployeeId = Guid.NewGuid(),
                CreatedAtUtc = DateTime.UtcNow,
                CreatedBy = actingUserId
            };
            await _db.Employees.AddAsync(emp, ct);
        }
        else
        {
            emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == request.EmployeeId!.Value && !e.IsDeleted, ct)
                ?? throw new EntityNotFoundException(nameof(Employee), request.EmployeeId!.Value);
            emp.UpdatedAtUtc = DateTime.UtcNow;
            emp.UpdatedBy = actingUserId;
        }

        emp.EmployeeCode = code;
        emp.FirstName = request.FirstName.Trim();
        emp.MiddleName = request.MiddleName?.Trim();
        emp.LastName = request.LastName.Trim();
        emp.Gender = request.Gender;
        emp.DateOfBirth = request.DateOfBirth;
        emp.BloodGroup = request.BloodGroup?.Trim();
        emp.MaritalStatus = request.MaritalStatus;
        emp.Nationality = string.IsNullOrWhiteSpace(request.Nationality) ? "Indian" : request.Nationality.Trim();
        emp.Mobile = request.Mobile.Trim();
        emp.AlternateMobile = request.AlternateMobile?.Trim();
        emp.Email = request.Email.Trim();
        emp.PresentAddress = request.PresentAddress?.Trim();
        emp.PermanentAddress = request.PermanentAddress?.Trim();
        emp.EmergencyContactName = request.EmergencyContactName?.Trim();
        emp.EmergencyContactPhone = request.EmergencyContactPhone?.Trim();
        emp.CompanyId = request.CompanyId;
        emp.BranchId = request.BranchId;
        emp.DepartmentId = request.DepartmentId;
        emp.DesignationId = request.DesignationId;
        emp.ReportingManagerId = request.ReportingManagerId;
        emp.UserId = request.LinkedUserId;
        emp.BiometricDeviceUserId = string.IsNullOrWhiteSpace(request.BiometricDeviceUserId) ? code : request.BiometricDeviceUserId.Trim();
        emp.JoiningDate = request.JoiningDate.Date;
        emp.ConfirmationDate = request.ConfirmationDate?.Date;
        emp.EmploymentType = request.EmploymentType;
        emp.EmploymentStatus = request.EmploymentStatus;
        emp.ProbationPeriodDays = request.ProbationPeriodDays;
        emp.WorkLocation = request.WorkLocation?.Trim();
        emp.UanNumber = request.UanNumber?.Trim();
        emp.EsicNumber = request.EsicNumber?.Trim();

        // Encrypt sensitive identity numbers at rest
        if (!string.IsNullOrWhiteSpace(request.PanPlaintext))
            emp.PanEncrypted = _protector.Protect(request.PanPlaintext.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(request.AadhaarPlaintext))
            emp.AadhaarEncrypted = _protector.Protect(request.AadhaarPlaintext.Trim());

        if (isNew)
        {
            var branchName = await _db.Branches.Where(b => b.BranchId == emp.BranchId).Select(b => b.BranchName).FirstOrDefaultAsync(ct);
            var deptName = await _db.Departments.Where(d => d.DepartmentId == emp.DepartmentId).Select(d => d.DepartmentName).FirstOrDefaultAsync(ct);
            var desigName = await _db.Designations.Where(d => d.DesignationId == emp.DesignationId).Select(d => d.DesignationName).FirstOrDefaultAsync(ct);

            await _db.EmployeeHistory.AddAsync(new EmployeeHistory
            {
                HistoryId = Guid.NewGuid(),
                EmployeeId = emp.EmployeeId,
                EventType = EmployeeHistoryEventType.Joined,
                EffectiveDate = emp.JoiningDate,
                ToBranchName = branchName,
                ToDepartmentName = deptName,
                ToDesignationName = desigName,
                Remarks = "Initial employee registration.",
                RecordedAtUtc = DateTime.UtcNow,
                RecordedBy = actingUserId
            }, ct);
        }

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, isNew ? "EmployeeCreated" : "EmployeeUpdated", ModuleCodes.Employees,
            nameof(Employee), emp.EmployeeId.ToString(), null, new { emp.EmployeeCode, emp.FullName, emp.EmploymentStatus },
            $"{(isNew ? "Registered" : "Updated")} employee '{emp.EmployeeCode} - {emp.FullName}'.", ct);

        return await GetProfileAsync(actingUserId, emp.EmployeeId, ct);
    }

    public async Task TransferOrPromoteAsync(Guid actingUserId, EmployeeTransferRequestDto request, bool isPromotion, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.EmployeeEdit, ct);

        var emp = await _db.Employees
            .Include(e => e.Branch)
            .Include(e => e.Department)
            .Include(e => e.Designation)
            .FirstOrDefaultAsync(e => e.EmployeeId == request.EmployeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), request.EmployeeId);

        var newBranch = await _db.Branches.FirstOrDefaultAsync(b => b.BranchId == request.NewBranchId, ct)
            ?? throw new EntityNotFoundException(nameof(Branch), request.NewBranchId);
        var newDept = await _db.Departments.FirstOrDefaultAsync(d => d.DepartmentId == request.NewDepartmentId, ct)
            ?? throw new EntityNotFoundException(nameof(Department), request.NewDepartmentId);
        var newDesig = await _db.Designations.FirstOrDefaultAsync(d => d.DesignationId == request.NewDesignationId, ct)
            ?? throw new EntityNotFoundException(nameof(Designation), request.NewDesignationId);

        var history = new EmployeeHistory
        {
            HistoryId = Guid.NewGuid(),
            EmployeeId = emp.EmployeeId,
            EventType = isPromotion ? EmployeeHistoryEventType.Promoted : EmployeeHistoryEventType.Transferred,
            EffectiveDate = request.EffectiveDate.Date,
            FromBranchName = emp.Branch.BranchName,
            ToBranchName = newBranch.BranchName,
            FromDepartmentName = emp.Department.DepartmentName,
            ToDepartmentName = newDept.DepartmentName,
            FromDesignationName = emp.Designation.DesignationName,
            ToDesignationName = newDesig.DesignationName,
            Remarks = request.Remarks,
            RecordedAtUtc = DateTime.UtcNow,
            RecordedBy = actingUserId
        };

        emp.BranchId = newBranch.BranchId;
        emp.DepartmentId = newDept.DepartmentId;
        emp.DesignationId = newDesig.DesignationId;
        emp.UpdatedAtUtc = DateTime.UtcNow;
        emp.UpdatedBy = actingUserId;

        await _db.EmployeeHistory.AddAsync(history, ct);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, isPromotion ? "EmployeePromoted" : "EmployeeTransferred", ModuleCodes.Employees,
            nameof(Employee), emp.EmployeeId.ToString(),
            new { history.FromBranchName, history.FromDepartmentName, history.FromDesignationName },
            new { history.ToBranchName, history.ToDepartmentName, history.ToDesignationName },
            $"{(isPromotion ? "Promoted" : "Transferred")} employee '{emp.EmployeeCode}'.", ct);
    }

    public async Task ChangeStatusAsync(Guid actingUserId, EmployeeStatusChangeRequestDto request, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.EmployeeEdit, ct);

        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == request.EmployeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), request.EmployeeId);

        var oldStatus = emp.EmploymentStatus;
        emp.EmploymentStatus = request.NewStatus;
        emp.UpdatedAtUtc = DateTime.UtcNow;
        emp.UpdatedBy = actingUserId;

        var eventType = request.NewStatus switch
        {
            EmploymentStatus.Resigned => EmployeeHistoryEventType.Resigned,
            EmploymentStatus.Terminated => EmployeeHistoryEventType.Terminated,
            EmploymentStatus.Rejoined => EmployeeHistoryEventType.Rejoined,
            _ => EmployeeHistoryEventType.StatusChanged
        };

        if (request.NewStatus == EmploymentStatus.Resigned) emp.ResignationDate = request.EffectiveDate.Date;
        if (request.NewStatus == EmploymentStatus.Terminated) emp.TerminationDate = request.EffectiveDate.Date;
        if (request.NewStatus == EmploymentStatus.Rejoined)
        {
            emp.RejoiningDate = request.EffectiveDate.Date;
            emp.EmploymentStatus = EmploymentStatus.Active;
        }

        await _db.EmployeeHistory.AddAsync(new EmployeeHistory
        {
            HistoryId = Guid.NewGuid(),
            EmployeeId = emp.EmployeeId,
            EventType = eventType,
            EffectiveDate = request.EffectiveDate.Date,
            Remarks = request.Remarks ?? $"Status changed from {oldStatus} to {request.NewStatus}.",
            RecordedAtUtc = DateTime.UtcNow,
            RecordedBy = actingUserId
        }, ct);

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, $"Employee{eventType}", ModuleCodes.Employees,
            nameof(Employee), emp.EmployeeId.ToString(),
            new { Status = oldStatus.ToString() }, new { Status = emp.EmploymentStatus.ToString() },
            $"Changed status of employee '{emp.EmployeeCode}' to {request.NewStatus}.", ct);
    }

    public async Task<EmployeeBankAccountDto> AddBankAccountAsync(Guid actingUserId, SaveBankAccountRequestDto request, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.EmployeeEdit, ct);

        if (string.IsNullOrWhiteSpace(request.AccountNumberPlaintext) || string.IsNullOrWhiteSpace(request.IfscCode))
            throw new ValidationException("Account Number and IFSC Code are required.");

        var plain = request.AccountNumberPlaintext.Trim();
        var last4 = plain.Length <= 4 ? plain : plain[^4..];

        if (request.IsPrimary)
        {
            var existing = await _db.EmployeeBankAccounts.Where(b => b.EmployeeId == request.EmployeeId).ToListAsync(ct);
            foreach (var b in existing) b.IsPrimary = false;
        }

        var acct = new EmployeeBankAccount
        {
            BankAccountId = Guid.NewGuid(),
            EmployeeId = request.EmployeeId,
            AccountHolderName = request.AccountHolderName.Trim(),
            BankName = request.BankName.Trim(),
            AccountNumberEncrypted = _protector.Protect(plain)!,
            AccountNumberLast4 = last4,
            IfscCode = request.IfscCode.Trim().ToUpperInvariant(),
            BranchName = request.BranchName?.Trim(),
            IsPrimary = request.IsPrimary,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _db.EmployeeBankAccounts.AddAsync(acct, ct);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "EmployeeBankAdded", ModuleCodes.Employees,
            nameof(EmployeeBankAccount), acct.BankAccountId.ToString(), null,
            new { acct.BankName, acct.IfscCode, AccountEnding = last4 },
            $"Added bank account ending in {last4} for employee {request.EmployeeId}.", ct);

        return new EmployeeBankAccountDto(acct.BankAccountId, acct.AccountHolderName, acct.BankName, $"****{last4}", acct.IfscCode, acct.BranchName, acct.IsPrimary);
    }

    public async Task<EmployeeDocumentDto> UploadDocumentAsync(Guid actingUserId, Guid employeeId, DocumentCategory category, string title, string fileName, byte[] fileBytes, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.EmployeeEdit, ct);

        var doc = new EmployeeDocument
        {
            DocumentId = Guid.NewGuid(),
            EmployeeId = employeeId,
            Category = category,
            Title = title.Trim(),
            FileName = Path.GetFileName(fileName),
            FileBytes = fileBytes,
            UploadedAtUtc = DateTime.UtcNow,
            UploadedBy = actingUserId
        };

        await _db.EmployeeDocuments.AddAsync(doc, ct);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "EmployeeDocumentUploaded", ModuleCodes.Employees,
            nameof(EmployeeDocument), doc.DocumentId.ToString(), null, new { doc.Category, doc.Title, doc.FileName },
            $"Uploaded document '{doc.Title}' for employee {employeeId}.", ct);

        return new EmployeeDocumentDto(doc.DocumentId, doc.Category, doc.Title, doc.FileName, doc.UploadedAtUtc);
    }

    public async Task LinkUserAccountAsync(Guid actingUserId, Guid employeeId, Guid userId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.EmployeeEdit, ct);

        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), employeeId);

        emp.UserId = userId;
        emp.UpdatedAtUtc = DateTime.UtcNow;
        emp.UpdatedBy = actingUserId;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "EmployeeLoginLinked", ModuleCodes.Employees,
            nameof(Employee), emp.EmployeeId.ToString(), null, new { emp.EmployeeCode, LinkedUserId = userId },
            $"Linked login account to existing employee '{emp.EmployeeCode} - {emp.FullName}'.", ct);
    }

    public async Task DeleteEmployeeAsync(Guid actingUserId, Guid employeeId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.EmployeeDelete, ct);

        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), employeeId);

        emp.IsDeleted = true;
        emp.UpdatedAtUtc = DateTime.UtcNow;
        emp.UpdatedBy = actingUserId;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "EmployeeDeleted", ModuleCodes.Employees,
            nameof(Employee), emp.EmployeeId.ToString(), new { emp.EmployeeCode }, null,
            $"Soft-deleted employee '{emp.EmployeeCode}'.", ct);
    }

    private EmployeeProfileDto MapProfile(Employee e, bool canSeeSensitive)
    {
        var pan = canSeeSensitive ? _protector.Unprotect(e.PanEncrypted) : _protector.Mask(e.PanEncrypted);
        var aadhaar = canSeeSensitive ? _protector.Unprotect(e.AadhaarEncrypted) : _protector.Mask(e.AadhaarEncrypted);

        var banks = e.BankAccounts.Where(b => b.IsActive).Select(b => new EmployeeBankAccountDto(
            b.BankAccountId,
            b.AccountHolderName,
            b.BankName,
            canSeeSensitive ? (_protector.Unprotect(b.AccountNumberEncrypted) ?? $"****{b.AccountNumberLast4}") : $"****{b.AccountNumberLast4}",
            b.IfscCode,
            b.BranchName,
            b.IsPrimary)).ToList();

        var docs = e.Documents.OrderByDescending(d => d.UploadedAtUtc)
            .Select(d => new EmployeeDocumentDto(d.DocumentId, d.Category, d.Title, d.FileName, d.UploadedAtUtc)).ToList();

        var hist = e.Histories.OrderByDescending(h => h.EffectiveDate)
            .Select(h => new EmployeeHistoryDto(
                h.HistoryId, h.EventType, h.EffectiveDate,
                h.FromBranchName, h.ToBranchName, h.FromDepartmentName, h.ToDepartmentName,
                h.FromDesignationName, h.ToDesignationName, h.Remarks, h.RecordedAtUtc)).ToList();

        return new EmployeeProfileDto(
            e.EmployeeId, e.EmployeeCode, e.FirstName, e.MiddleName, e.LastName,
            e.Gender, e.DateOfBirth, e.BloodGroup, e.MaritalStatus, e.Nationality,
            e.Mobile, e.AlternateMobile, e.Email, e.PresentAddress, e.PermanentAddress,
            e.EmergencyContactName, e.EmergencyContactPhone,
            e.CompanyId, e.BranchId, e.DepartmentId, e.DesignationId,
            e.ReportingManagerId, e.UserId, e.BiometricDeviceUserId,
            e.JoiningDate, e.ConfirmationDate, e.EmploymentType, e.EmploymentStatus,
            e.ProbationPeriodDays, e.WorkLocation,
            pan, aadhaar, e.UanNumber, e.EsicNumber,
            banks, docs, hist);
    }
}
