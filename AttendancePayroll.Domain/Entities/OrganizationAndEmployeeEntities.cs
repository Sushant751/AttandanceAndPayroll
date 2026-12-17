using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Domain.Entities;

public class Company
{
    public Guid CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string CompanyCode { get; set; } = string.Empty;
    public byte[]? LogoBytes { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? Pan { get; set; }
    public string? Tan { get; set; }
    public string? GstNumber { get; set; }
    public string? Address { get; set; }
    public string? State { get; set; }
    public string? City { get; set; }
    public string? PinCode { get; set; }
    public string? ContactNumber { get; set; }
    public string? Email { get; set; }
    public string? Website { get; set; }
    public string FinancialYear { get; set; } = "2026-2027";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<Branch> Branches { get; set; } = new List<Branch>();
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}

public class Branch
{
    public Guid BranchId { get; set; }
    public Guid CompanyId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string BranchCode { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? State { get; set; }
    public string? City { get; set; }
    public string? PinCode { get; set; }
    public string? ContactPerson { get; set; }
    public string? ContactNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Company Company { get; set; } = null!;
    public ICollection<Department> Departments { get; set; } = new List<Department>();
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}

public class Department
{
    public Guid DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string DepartmentCode { get; set; } = string.Empty;
    public Guid? DepartmentHeadEmployeeId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }

    public Branch Branch { get; set; } = null!;
    public ICollection<Designation> Designations { get; set; } = new List<Designation>();
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}

public class Designation
{
    public Guid DesignationId { get; set; }
    public Guid DepartmentId { get; set; }
    public string DesignationName { get; set; } = string.Empty;
    public string DesignationCode { get; set; } = string.Empty;
    public string? Grade { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }

    public Department Department { get; set; } = null!;
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}

public class Employee
{
    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;

    // Personal Details
    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }
    public string LastName { get; set; } = string.Empty;
    public byte[]? ProfilePhotoBytes { get; set; }
    public Gender Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? BloodGroup { get; set; }
    public MaritalStatus MaritalStatus { get; set; }
    public string? Nationality { get; set; } = "Indian";

    // Contact Details
    public string Mobile { get; set; } = string.Empty;
    public string? AlternateMobile { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? PresentAddress { get; set; }
    public string? PermanentAddress { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }

    // Employment Details
    public Guid CompanyId { get; set; }
    public Guid BranchId { get; set; }
    public Guid DepartmentId { get; set; }
    public Guid DesignationId { get; set; }
    public Guid? ReportingManagerId { get; set; }
    public Guid? UserId { get; set; }
    public string? BiometricDeviceUserId { get; set; }
    public DateTime JoiningDate { get; set; }
    public DateTime? ConfirmationDate { get; set; }
    public DateTime? ResignationDate { get; set; }
    public DateTime? TerminationDate { get; set; }
    public DateTime? RejoiningDate { get; set; }
    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;
    public EmploymentStatus EmploymentStatus { get; set; } = EmploymentStatus.Active;
    public int ProbationPeriodDays { get; set; } = 90;
    public string? WorkLocation { get; set; }

    // Identity Details (Sensitive values encrypted at rest via ISensitiveDataProtector)
    public string? PanEncrypted { get; set; }
    public string? AadhaarEncrypted { get; set; }
    public string? UanNumber { get; set; }
    public string? EsicNumber { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Company Company { get; set; } = null!;
    public Branch Branch { get; set; } = null!;
    public Department Department { get; set; } = null!;
    public Designation Designation { get; set; } = null!;
    public Employee? ReportingManager { get; set; }
    public User? LinkedUser { get; set; }

    public ICollection<EmployeeBankAccount> BankAccounts { get; set; } = new List<EmployeeBankAccount>();
    public ICollection<EmployeeDocument> Documents { get; set; } = new List<EmployeeDocument>();
    public ICollection<EmployeeHistory> Histories { get; set; } = new List<EmployeeHistory>();

    public string FullName => string.Join(" ", new[] { FirstName, MiddleName, LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

public class EmployeeBankAccount
{
    public Guid BankAccountId { get; set; }
    public Guid EmployeeId { get; set; }
    public string AccountHolderName { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string AccountNumberEncrypted { get; set; } = string.Empty;
    public string AccountNumberLast4 { get; set; } = string.Empty;
    public string IfscCode { get; set; } = string.Empty;
    public string? BranchName { get; set; }
    public bool IsPrimary { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }

    public Employee Employee { get; set; } = null!;
}

public class EmployeeDocument
{
    public Guid DocumentId { get; set; }
    public Guid EmployeeId { get; set; }
    public DocumentCategory Category { get; set; }
    public string Title { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? ContentType { get; set; }
    public byte[] FileBytes { get; set; } = [];
    public DateTime UploadedAtUtc { get; set; }
    public Guid? UploadedBy { get; set; }

    public Employee Employee { get; set; } = null!;
}

public class EmployeeHistory
{
    public Guid HistoryId { get; set; }
    public Guid EmployeeId { get; set; }
    public EmployeeHistoryEventType EventType { get; set; }
    public DateTime EffectiveDate { get; set; }
    public string? FromBranchName { get; set; }
    public string? ToBranchName { get; set; }
    public string? FromDepartmentName { get; set; }
    public string? ToDepartmentName { get; set; }
    public string? FromDesignationName { get; set; }
    public string? ToDesignationName { get; set; }
    public string? Remarks { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public Guid? RecordedBy { get; set; }

    public Employee Employee { get; set; } = null!;
}
