using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Data;
using AttendancePayroll.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Services;

public sealed class OrganizationService : IOrganizationService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _audit;

    public OrganizationService(AttendancePayrollDbContext db, IPermissionService permissions, IAuditLogService audit)
    {
        _db = db;
        _permissions = permissions;
        _audit = audit;
    }

    public async Task<IReadOnlyList<CompanyDto>> GetCompaniesAsync(Guid actingUserId, CancellationToken ct = default)
    {
        await EnsureAnyOrgReadAsync(actingUserId, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.Companies.AsNoTracking().AsQueryable();
        if (scope.HasValue) q = q.Where(c => c.CompanyId == scope.Value);

        return await q
            .OrderBy(c => c.CompanyName)
            .Select(c => new CompanyDto(
                c.CompanyId, c.CompanyName, c.CompanyCode, c.RegistrationNumber,
                c.Pan, c.Tan, c.GstNumber, c.Address, c.State, c.City, c.PinCode,
                c.ContactNumber, c.Email, c.Website, c.FinancialYear, c.IsActive))
            .ToListAsync(ct);
    }

    public async Task<CompanyDto> SaveCompanyAsync(Guid actingUserId, SaveCompanyRequestDto request, CancellationToken ct = default)
    {
        var isNew = !request.CompanyId.HasValue || request.CompanyId.Value == Guid.Empty;
        await _permissions.EnsurePermissionAsync(actingUserId, isNew ? PermissionCodes.CompanyAdd : PermissionCodes.CompanyEdit, ct);
        if (isNew)
            await CompanyScopeHelper.EnsureSuperAdminAsync(_db, actingUserId, "create new organizations", ct);
        else
            await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, request.CompanyId!.Value, ct);

        if (string.IsNullOrWhiteSpace(request.CompanyName) || string.IsNullOrWhiteSpace(request.CompanyCode))
            throw new ValidationException("Company Name and Company Code are required.");

        var code = request.CompanyCode.Trim().ToUpperInvariant();
        Company entity;
        if (isNew)
        {
            if (await _db.Companies.AnyAsync(c => c.CompanyCode == code, ct))
                throw new ValidationException($"Company code '{code}' already exists.");

            entity = new Company
            {
                CompanyId = Guid.NewGuid(),
                CreatedAtUtc = DateTime.UtcNow,
                CreatedBy = actingUserId
            };
            await _db.Companies.AddAsync(entity, ct);
        }
        else
        {
            entity = await _db.Companies.FirstOrDefaultAsync(c => c.CompanyId == request.CompanyId!.Value, ct)
                ?? throw new EntityNotFoundException(nameof(Company), request.CompanyId!.Value);
            entity.UpdatedAtUtc = DateTime.UtcNow;
            entity.UpdatedBy = actingUserId;
        }

        entity.CompanyName = request.CompanyName.Trim();
        entity.CompanyCode = code;
        entity.RegistrationNumber = request.RegistrationNumber?.Trim();
        entity.Pan = request.Pan?.Trim().ToUpperInvariant();
        entity.Tan = request.Tan?.Trim().ToUpperInvariant();
        entity.GstNumber = request.GstNumber?.Trim().ToUpperInvariant();
        entity.Address = request.Address?.Trim();
        entity.State = request.State?.Trim();
        entity.City = request.City?.Trim();
        entity.PinCode = request.PinCode?.Trim();
        entity.ContactNumber = request.ContactNumber?.Trim();
        entity.Email = request.Email?.Trim();
        entity.Website = request.Website?.Trim();
        entity.FinancialYear = string.IsNullOrWhiteSpace(request.FinancialYear) ? "2026-2027" : request.FinancialYear.Trim();
        entity.IsActive = request.IsActive;

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, isNew ? "CompanyCreated" : "CompanyUpdated", ModuleCodes.Organization,
            nameof(Company), entity.CompanyId.ToString(), null, new { entity.CompanyCode, entity.CompanyName, entity.IsActive },
            $"{(isNew ? "Created" : "Updated")} company '{entity.CompanyName}'.", ct);

        return new CompanyDto(
            entity.CompanyId, entity.CompanyName, entity.CompanyCode, entity.RegistrationNumber,
            entity.Pan, entity.Tan, entity.GstNumber, entity.Address, entity.State, entity.City,
            entity.PinCode, entity.ContactNumber, entity.Email, entity.Website, entity.FinancialYear, entity.IsActive);
    }

    public async Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid actingUserId, Guid? companyId = null, CancellationToken ct = default)
    {
        await EnsureAnyOrgReadAsync(actingUserId, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.Branches.AsNoTracking().Include(b => b.Company).AsQueryable();
        if (scope.HasValue) q = q.Where(b => b.CompanyId == scope.Value);
        else if (companyId.HasValue && companyId.Value != Guid.Empty) q = q.Where(b => b.CompanyId == companyId.Value);

        return await q.OrderBy(b => b.BranchName)
            .Select(b => new BranchDto(
                b.BranchId, b.CompanyId, b.Company.CompanyName, b.BranchName, b.BranchCode,
                b.Address, b.State, b.City, b.PinCode, b.ContactPerson, b.ContactNumber, b.IsActive))
            .ToListAsync(ct);
    }

    public async Task<BranchDto> SaveBranchAsync(Guid actingUserId, SaveBranchRequestDto request, CancellationToken ct = default)
    {
        var isNew = !request.BranchId.HasValue || request.BranchId.Value == Guid.Empty;
        await _permissions.EnsurePermissionAsync(actingUserId, isNew ? PermissionCodes.BranchAdd : PermissionCodes.BranchEdit, ct);
        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, request.CompanyId, ct);

        if (string.IsNullOrWhiteSpace(request.BranchName) || string.IsNullOrWhiteSpace(request.BranchCode))
            throw new ValidationException("Branch Name and Branch Code are required.");

        var code = request.BranchCode.Trim().ToUpperInvariant();
        Branch entity;
        if (isNew)
        {
            if (await _db.Branches.AnyAsync(b => b.CompanyId == request.CompanyId && b.BranchCode == code, ct))
                throw new ValidationException($"Branch code '{code}' already exists for this company.");

            entity = new Branch { BranchId = Guid.NewGuid(), CompanyId = request.CompanyId, CreatedAtUtc = DateTime.UtcNow, CreatedBy = actingUserId };
            await _db.Branches.AddAsync(entity, ct);
        }
        else
        {
            entity = await _db.Branches.FirstOrDefaultAsync(b => b.BranchId == request.BranchId!.Value, ct)
                ?? throw new EntityNotFoundException(nameof(Branch), request.BranchId!.Value);
            entity.UpdatedAtUtc = DateTime.UtcNow;
            entity.UpdatedBy = actingUserId;
        }

        entity.BranchName = request.BranchName.Trim();
        entity.BranchCode = code;
        entity.Address = request.Address?.Trim();
        entity.State = request.State?.Trim();
        entity.City = request.City?.Trim();
        entity.PinCode = request.PinCode?.Trim();
        entity.ContactPerson = request.ContactPerson?.Trim();
        entity.ContactNumber = request.ContactNumber?.Trim();
        entity.IsActive = request.IsActive;

        await _db.SaveChangesAsync(ct);
        var companyName = await _db.Companies.Where(c => c.CompanyId == entity.CompanyId).Select(c => c.CompanyName).FirstOrDefaultAsync(ct) ?? "";

        await _audit.LogAsync(actingUserId, null, isNew ? "BranchCreated" : "BranchUpdated", ModuleCodes.Organization,
            nameof(Branch), entity.BranchId.ToString(), null, new { entity.BranchCode, entity.BranchName },
            $"{(isNew ? "Created" : "Updated")} branch '{entity.BranchName}'.", ct);

        return new BranchDto(entity.BranchId, entity.CompanyId, companyName, entity.BranchName, entity.BranchCode,
            entity.Address, entity.State, entity.City, entity.PinCode, entity.ContactPerson, entity.ContactNumber, entity.IsActive);
    }

    public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(Guid actingUserId, Guid? branchId = null, CancellationToken ct = default)
    {
        await EnsureAnyOrgReadAsync(actingUserId, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.Departments.AsNoTracking().Include(d => d.Branch).AsQueryable();
        if (scope.HasValue) q = q.Where(d => d.Branch.CompanyId == scope.Value);
        if (branchId.HasValue && branchId.Value != Guid.Empty)
            q = q.Where(d => d.BranchId == branchId.Value);

        return await q.OrderBy(d => d.DepartmentName)
            .Select(d => new DepartmentDto(d.DepartmentId, d.BranchId, d.Branch.BranchName, d.DepartmentName, d.DepartmentCode, d.DepartmentHeadEmployeeId, d.IsActive))
            .ToListAsync(ct);
    }

    public async Task<DepartmentDto> SaveDepartmentAsync(Guid actingUserId, SaveDepartmentRequestDto request, CancellationToken ct = default)
    {
        var isNew = !request.DepartmentId.HasValue || request.DepartmentId.Value == Guid.Empty;
        await _permissions.EnsurePermissionAsync(actingUserId, isNew ? PermissionCodes.DepartmentAdd : PermissionCodes.DepartmentEdit, ct);
        var branchCompanyId = await _db.Branches.AsNoTracking().Where(b => b.BranchId == request.BranchId).Select(b => (Guid?)b.CompanyId).FirstOrDefaultAsync(ct)
            ?? throw new EntityNotFoundException(nameof(Branch), request.BranchId);
        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, branchCompanyId, ct);

        if (string.IsNullOrWhiteSpace(request.DepartmentName) || string.IsNullOrWhiteSpace(request.DepartmentCode))
            throw new ValidationException("Department Name and Code are required.");

        var code = request.DepartmentCode.Trim().ToUpperInvariant();
        Department entity;
        if (isNew)
        {
            if (await _db.Departments.AnyAsync(d => d.BranchId == request.BranchId && d.DepartmentCode == code, ct))
                throw new ValidationException($"Department code '{code}' already exists in this branch.");
            entity = new Department { DepartmentId = Guid.NewGuid(), BranchId = request.BranchId, CreatedAtUtc = DateTime.UtcNow };
            await _db.Departments.AddAsync(entity, ct);
        }
        else
        {
            entity = await _db.Departments.FirstOrDefaultAsync(d => d.DepartmentId == request.DepartmentId!.Value, ct)
                ?? throw new EntityNotFoundException(nameof(Department), request.DepartmentId!.Value);
            entity.UpdatedAtUtc = DateTime.UtcNow;
        }

        entity.DepartmentName = request.DepartmentName.Trim();
        entity.DepartmentCode = code;
        entity.DepartmentHeadEmployeeId = request.DepartmentHeadEmployeeId;
        entity.IsActive = request.IsActive;

        await _db.SaveChangesAsync(ct);
        var branchName = await _db.Branches.Where(b => b.BranchId == entity.BranchId).Select(b => b.BranchName).FirstOrDefaultAsync(ct) ?? "";

        await _audit.LogAsync(actingUserId, null, isNew ? "DepartmentCreated" : "DepartmentUpdated", ModuleCodes.Organization,
            nameof(Department), entity.DepartmentId.ToString(), null, new { entity.DepartmentCode, entity.DepartmentName },
            $"{(isNew ? "Created" : "Updated")} department '{entity.DepartmentName}'.", ct);

        return new DepartmentDto(entity.DepartmentId, entity.BranchId, branchName, entity.DepartmentName, entity.DepartmentCode, entity.DepartmentHeadEmployeeId, entity.IsActive);
    }

    public async Task<IReadOnlyList<DesignationDto>> GetDesignationsAsync(Guid actingUserId, Guid? departmentId = null, CancellationToken ct = default)
    {
        await EnsureAnyOrgReadAsync(actingUserId, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.Designations.AsNoTracking().Include(d => d.Department).ThenInclude(dep => dep.Branch).AsQueryable();
        if (scope.HasValue) q = q.Where(d => d.Department.Branch.CompanyId == scope.Value);
        if (departmentId.HasValue && departmentId.Value != Guid.Empty)
            q = q.Where(d => d.DepartmentId == departmentId.Value);

        return await q.OrderBy(d => d.DesignationName)
            .Select(d => new DesignationDto(d.DesignationId, d.DepartmentId, d.Department.DepartmentName, d.DesignationName, d.DesignationCode, d.Grade, d.Description, d.IsActive))
            .ToListAsync(ct);
    }

    public async Task<DesignationDto> SaveDesignationAsync(Guid actingUserId, SaveDesignationRequestDto request, CancellationToken ct = default)
    {
        var isNew = !request.DesignationId.HasValue || request.DesignationId.Value == Guid.Empty;
        await _permissions.EnsurePermissionAsync(actingUserId, isNew ? PermissionCodes.DesignationAdd : PermissionCodes.DesignationEdit, ct);
        var deptCompanyId = await _db.Departments.AsNoTracking().Where(d => d.DepartmentId == request.DepartmentId).Select(d => (Guid?)d.Branch.CompanyId).FirstOrDefaultAsync(ct)
            ?? throw new EntityNotFoundException(nameof(Department), request.DepartmentId);
        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, deptCompanyId, ct);

        if (string.IsNullOrWhiteSpace(request.DesignationName) || string.IsNullOrWhiteSpace(request.DesignationCode))
            throw new ValidationException("Designation Name and Code are required.");

        var code = request.DesignationCode.Trim().ToUpperInvariant();
        Designation entity;
        if (isNew)
        {
            if (await _db.Designations.AnyAsync(d => d.DepartmentId == request.DepartmentId && d.DesignationCode == code, ct))
                throw new ValidationException($"Designation code '{code}' already exists in this department.");
            entity = new Designation { DesignationId = Guid.NewGuid(), DepartmentId = request.DepartmentId, CreatedAtUtc = DateTime.UtcNow };
            await _db.Designations.AddAsync(entity, ct);
        }
        else
        {
            entity = await _db.Designations.FirstOrDefaultAsync(d => d.DesignationId == request.DesignationId!.Value, ct)
                ?? throw new EntityNotFoundException(nameof(Designation), request.DesignationId!.Value);
            entity.UpdatedAtUtc = DateTime.UtcNow;
        }

        entity.DesignationName = request.DesignationName.Trim();
        entity.DesignationCode = code;
        entity.Grade = request.Grade?.Trim();
        entity.Description = request.Description?.Trim();
        entity.IsActive = request.IsActive;

        await _db.SaveChangesAsync(ct);
        var deptName = await _db.Departments.Where(d => d.DepartmentId == entity.DepartmentId).Select(d => d.DepartmentName).FirstOrDefaultAsync(ct) ?? "";

        await _audit.LogAsync(actingUserId, null, isNew ? "DesignationCreated" : "DesignationUpdated", ModuleCodes.Organization,
            nameof(Designation), entity.DesignationId.ToString(), null, new { entity.DesignationCode, entity.DesignationName },
            $"{(isNew ? "Created" : "Updated")} designation '{entity.DesignationName}'.", ct);

        return new DesignationDto(entity.DesignationId, entity.DepartmentId, deptName, entity.DesignationName, entity.DesignationCode, entity.Grade, entity.Description, entity.IsActive);
    }

    private async Task EnsureAnyOrgReadAsync(Guid actingUserId, CancellationToken ct)
    {
        if (await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.CompanyView) ||
            await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.BranchView) ||
            await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.EmployeeView) ||
            await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.ShiftView) ||
            await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.BiometricView) ||
            await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayrollView))
        {
            return;
        }
        throw new UnauthorizedOperationException("Access denied. Missing organization view permission.", PermissionCodes.CompanyView);
    }
}
