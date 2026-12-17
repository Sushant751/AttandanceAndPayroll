using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AttendancePayroll.Infrastructure.Configurations;

public sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("Companies");
        builder.HasKey(c => c.CompanyId);
        builder.Property(c => c.CompanyId).ValueGeneratedNever();
        builder.Property(c => c.CompanyName).HasMaxLength(200).IsRequired();
        builder.Property(c => c.CompanyCode).HasMaxLength(30).IsRequired();
        builder.Property(c => c.RegistrationNumber).HasMaxLength(80);
        builder.Property(c => c.Pan).HasMaxLength(20);
        builder.Property(c => c.Tan).HasMaxLength(20);
        builder.Property(c => c.GstNumber).HasMaxLength(30);
        builder.Property(c => c.Address).HasMaxLength(500);
        builder.Property(c => c.State).HasMaxLength(100);
        builder.Property(c => c.City).HasMaxLength(100);
        builder.Property(c => c.PinCode).HasMaxLength(20);
        builder.Property(c => c.ContactNumber).HasMaxLength(30);
        builder.Property(c => c.Email).HasMaxLength(200);
        builder.Property(c => c.Website).HasMaxLength(200);
        builder.Property(c => c.FinancialYear).HasMaxLength(20).IsRequired();
        builder.Property(c => c.RowVersion).IsRowVersion().IsConcurrencyToken();
        builder.HasIndex(c => c.CompanyCode).IsUnique().HasDatabaseName("UX_Companies_Code");
    }
}

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("Branches");
        builder.HasKey(b => b.BranchId);
        builder.Property(b => b.BranchId).ValueGeneratedNever();
        builder.Property(b => b.BranchName).HasMaxLength(150).IsRequired();
        builder.Property(b => b.BranchCode).HasMaxLength(30).IsRequired();
        builder.Property(b => b.Address).HasMaxLength(500);
        builder.Property(b => b.State).HasMaxLength(100);
        builder.Property(b => b.City).HasMaxLength(100);
        builder.Property(b => b.PinCode).HasMaxLength(20);
        builder.Property(b => b.ContactPerson).HasMaxLength(150);
        builder.Property(b => b.ContactNumber).HasMaxLength(30);
        builder.Property(b => b.RowVersion).IsRowVersion().IsConcurrencyToken();
        builder.HasOne(b => b.Company).WithMany(c => c.Branches).HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => new { b.CompanyId, b.BranchCode }).IsUnique().HasDatabaseName("UX_Branches_Company_Code");
    }
}

public sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("Departments");
        builder.HasKey(d => d.DepartmentId);
        builder.Property(d => d.DepartmentId).ValueGeneratedNever();
        builder.Property(d => d.DepartmentName).HasMaxLength(150).IsRequired();
        builder.Property(d => d.DepartmentCode).HasMaxLength(30).IsRequired();
        builder.HasOne(d => d.Branch).WithMany(b => b.Departments).HasForeignKey(d => d.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => new { d.BranchId, d.DepartmentCode }).IsUnique().HasDatabaseName("UX_Departments_Branch_Code");
    }
}

public sealed class DesignationConfiguration : IEntityTypeConfiguration<Designation>
{
    public void Configure(EntityTypeBuilder<Designation> builder)
    {
        builder.ToTable("Designations");
        builder.HasKey(d => d.DesignationId);
        builder.Property(d => d.DesignationId).ValueGeneratedNever();
        builder.Property(d => d.DesignationName).HasMaxLength(150).IsRequired();
        builder.Property(d => d.DesignationCode).HasMaxLength(30).IsRequired();
        builder.Property(d => d.Grade).HasMaxLength(30);
        builder.Property(d => d.Description).HasMaxLength(500);
        builder.HasOne(d => d.Department).WithMany(dep => dep.Designations).HasForeignKey(d => d.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => new { d.DepartmentId, d.DesignationCode }).IsUnique().HasDatabaseName("UX_Designations_Dept_Code");
    }
}

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees");
        builder.HasKey(e => e.EmployeeId);
        builder.Property(e => e.EmployeeId).ValueGeneratedNever();
        builder.Property(e => e.EmployeeCode).HasMaxLength(40).IsRequired();
        builder.Property(e => e.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(e => e.MiddleName).HasMaxLength(100);
        builder.Property(e => e.LastName).HasMaxLength(100).IsRequired();
        builder.Property(e => e.BloodGroup).HasMaxLength(10);
        builder.Property(e => e.Nationality).HasMaxLength(60);
        builder.Property(e => e.Mobile).HasMaxLength(25).IsRequired();
        builder.Property(e => e.AlternateMobile).HasMaxLength(25);
        builder.Property(e => e.Email).HasMaxLength(200).IsRequired();
        builder.Property(e => e.PresentAddress).HasMaxLength(500);
        builder.Property(e => e.PermanentAddress).HasMaxLength(500);
        builder.Property(e => e.EmergencyContactName).HasMaxLength(150);
        builder.Property(e => e.EmergencyContactPhone).HasMaxLength(25);
        builder.Property(e => e.BiometricDeviceUserId).HasMaxLength(50);
        builder.Property(e => e.WorkLocation).HasMaxLength(150);
        builder.Property(e => e.PanEncrypted).HasMaxLength(300);
        builder.Property(e => e.AadhaarEncrypted).HasMaxLength(300);
        builder.Property(e => e.UanNumber).HasMaxLength(30);
        builder.Property(e => e.EsicNumber).HasMaxLength(30);
        builder.Property(e => e.RowVersion).IsRowVersion().IsConcurrencyToken();
        builder.Ignore(e => e.FullName);

        builder.HasOne(e => e.Company).WithMany(c => c.Employees).HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Branch).WithMany(b => b.Employees).HasForeignKey(e => e.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Department).WithMany(d => d.Employees).HasForeignKey(e => e.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Designation).WithMany(d => d.Employees).HasForeignKey(e => e.DesignationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.ReportingManager).WithMany().HasForeignKey(e => e.ReportingManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.LinkedUser).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(e => e.EmployeeCode).IsUnique().HasDatabaseName("UX_Employees_Code");
        builder.HasIndex(e => e.BiometricDeviceUserId).HasDatabaseName("IX_Employees_BiometricId");
        builder.HasIndex(e => new { e.CompanyId, e.BranchId, e.EmploymentStatus }).HasDatabaseName("IX_Employees_Org_Status");
    }
}

public sealed class EmployeeBankAccountConfiguration : IEntityTypeConfiguration<EmployeeBankAccount>
{
    public void Configure(EntityTypeBuilder<EmployeeBankAccount> builder)
    {
        builder.ToTable("EmployeeBankAccounts");
        builder.HasKey(b => b.BankAccountId);
        builder.Property(b => b.BankAccountId).ValueGeneratedNever();
        builder.Property(b => b.AccountHolderName).HasMaxLength(150).IsRequired();
        builder.Property(b => b.BankName).HasMaxLength(150).IsRequired();
        builder.Property(b => b.AccountNumberEncrypted).HasMaxLength(300).IsRequired();
        builder.Property(b => b.AccountNumberLast4).HasMaxLength(10).IsRequired();
        builder.Property(b => b.IfscCode).HasMaxLength(20).IsRequired();
        builder.Property(b => b.BranchName).HasMaxLength(150);
        builder.HasOne(b => b.Employee).WithMany(e => e.BankAccounts).HasForeignKey(b => b.EmployeeId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class EmployeeDocumentConfiguration : IEntityTypeConfiguration<EmployeeDocument>
{
    public void Configure(EntityTypeBuilder<EmployeeDocument> builder)
    {
        builder.ToTable("EmployeeDocuments");
        builder.HasKey(d => d.DocumentId);
        builder.Property(d => d.DocumentId).ValueGeneratedNever();
        builder.Property(d => d.Title).HasMaxLength(200).IsRequired();
        builder.Property(d => d.FileName).HasMaxLength(255).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(100);
        builder.HasOne(d => d.Employee).WithMany(e => e.Documents).HasForeignKey(d => d.EmployeeId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class EmployeeHistoryConfiguration : IEntityTypeConfiguration<EmployeeHistory>
{
    public void Configure(EntityTypeBuilder<EmployeeHistory> builder)
    {
        builder.ToTable("EmployeeHistory");
        builder.HasKey(h => h.HistoryId);
        builder.Property(h => h.HistoryId).ValueGeneratedNever();
        builder.Property(h => h.FromBranchName).HasMaxLength(150);
        builder.Property(h => h.ToBranchName).HasMaxLength(150);
        builder.Property(h => h.FromDepartmentName).HasMaxLength(150);
        builder.Property(h => h.ToDepartmentName).HasMaxLength(150);
        builder.Property(h => h.FromDesignationName).HasMaxLength(150);
        builder.Property(h => h.ToDesignationName).HasMaxLength(150);
        builder.Property(h => h.Remarks).HasMaxLength(1000);
        builder.HasOne(h => h.Employee).WithMany(e => e.Histories).HasForeignKey(h => h.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(h => new { h.EmployeeId, h.EffectiveDate }).HasDatabaseName("IX_EmployeeHistory_Emp_Date");
    }
}
