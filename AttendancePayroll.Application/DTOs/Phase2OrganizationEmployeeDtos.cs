using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Application.DTOs;

public sealed record CompanyDto(
    Guid CompanyId, string CompanyName, string CompanyCode, string? RegistrationNumber,
    string? Pan, string? Tan, string? GstNumber, string? Address, string? State, string? City,
    string? PinCode, string? ContactNumber, string? Email, string? Website, string FinancialYear, bool IsActive);

public sealed record SaveCompanyRequestDto(
    Guid? CompanyId, string CompanyName, string CompanyCode, string? RegistrationNumber,
    string? Pan, string? Tan, string? GstNumber, string? Address, string? State, string? City,
    string? PinCode, string? ContactNumber, string? Email, string? Website, string FinancialYear, bool IsActive);

public sealed record BranchDto(
    Guid BranchId, Guid CompanyId, string CompanyName, string BranchName, string BranchCode,
    string? Address, string? State, string? City, string? PinCode, string? ContactPerson, string? ContactNumber, bool IsActive);

public sealed record SaveBranchRequestDto(
    Guid? BranchId, Guid CompanyId, string BranchName, string BranchCode,
    string? Address, string? State, string? City, string? PinCode, string? ContactPerson, string? ContactNumber, bool IsActive);

public sealed record DepartmentDto(
    Guid DepartmentId, Guid BranchId, string BranchName, string DepartmentName, string DepartmentCode,
    Guid? DepartmentHeadEmployeeId, bool IsActive);

public sealed record SaveDepartmentRequestDto(
    Guid? DepartmentId, Guid BranchId, string DepartmentName, string DepartmentCode, Guid? DepartmentHeadEmployeeId, bool IsActive);

public sealed record DesignationDto(
    Guid DesignationId, Guid DepartmentId, string DepartmentName, string DesignationName, string DesignationCode,
    string? Grade, string? Description, bool IsActive);

public sealed record SaveDesignationRequestDto(
    Guid? DesignationId, Guid DepartmentId, string DesignationName, string DesignationCode, string? Grade, string? Description, bool IsActive);

public sealed record EmployeeListItemDto(
    Guid EmployeeId, string EmployeeCode, string FullName, string Email, string Mobile,
    Guid CompanyId, string CompanyName, Guid BranchId, string BranchName,
    Guid DepartmentId, string DepartmentName, Guid DesignationId, string DesignationName,
    DateTime JoiningDate, EmploymentType EmploymentType, EmploymentStatus EmploymentStatus,
    string? BiometricDeviceUserId, Guid? LinkedUserId);

public sealed record EmployeeProfileDto(
    Guid EmployeeId, string EmployeeCode, string FirstName, string? MiddleName, string LastName,
    Gender Gender, DateTime? DateOfBirth, string? BloodGroup, MaritalStatus MaritalStatus, string? Nationality,
    string Mobile, string? AlternateMobile, string Email, string? PresentAddress, string? PermanentAddress,
    string? EmergencyContactName, string? EmergencyContactPhone,
    Guid CompanyId, Guid BranchId, Guid DepartmentId, Guid DesignationId,
    Guid? ReportingManagerId, Guid? LinkedUserId, string? BiometricDeviceUserId,
    DateTime JoiningDate, DateTime? ConfirmationDate, EmploymentType EmploymentType, EmploymentStatus EmploymentStatus,
    int ProbationPeriodDays, string? WorkLocation,
    string? PanDisplay, string? AadhaarDisplay, string? UanNumber, string? EsicNumber,
    IReadOnlyList<EmployeeBankAccountDto> BankAccounts,
    IReadOnlyList<EmployeeDocumentDto> Documents,
    IReadOnlyList<EmployeeHistoryDto> Histories);

public sealed record SaveEmployeeRequestDto(
    Guid? EmployeeId, string EmployeeCode, string FirstName, string? MiddleName, string LastName,
    Gender Gender, DateTime? DateOfBirth, string? BloodGroup, MaritalStatus MaritalStatus, string? Nationality,
    string Mobile, string? AlternateMobile, string Email, string? PresentAddress, string? PermanentAddress,
    string? EmergencyContactName, string? EmergencyContactPhone,
    Guid CompanyId, Guid BranchId, Guid DepartmentId, Guid DesignationId,
    Guid? ReportingManagerId, Guid? LinkedUserId, string? BiometricDeviceUserId,
    DateTime JoiningDate, DateTime? ConfirmationDate, EmploymentType EmploymentType, EmploymentStatus EmploymentStatus,
    int ProbationPeriodDays, string? WorkLocation,
    string? PanPlaintext, string? AadhaarPlaintext, string? UanNumber, string? EsicNumber);

public sealed record EmployeeBankAccountDto(
    Guid BankAccountId, string AccountHolderName, string BankName, string AccountNumberDisplay,
    string IfscCode, string? BranchName, bool IsPrimary);

public sealed record SaveBankAccountRequestDto(
    Guid EmployeeId, string AccountHolderName, string BankName, string AccountNumberPlaintext,
    string IfscCode, string? BranchName, bool IsPrimary);

public sealed record EmployeeDocumentDto(
    Guid DocumentId, DocumentCategory Category, string Title, string FileName, DateTime UploadedAtUtc);

public sealed record EmployeeHistoryDto(
    Guid HistoryId, EmployeeHistoryEventType EventType, DateTime EffectiveDate,
    string? FromBranchName, string? ToBranchName, string? FromDepartmentName, string? ToDepartmentName,
    string? FromDesignationName, string? ToDesignationName, string? Remarks, DateTime RecordedAtUtc);

public sealed record EmployeeTransferRequestDto(
    Guid EmployeeId, Guid NewBranchId, Guid NewDepartmentId, Guid NewDesignationId, DateTime EffectiveDate, string? Remarks);

public sealed record EmployeeStatusChangeRequestDto(
    Guid EmployeeId, EmploymentStatus NewStatus, DateTime EffectiveDate, string? Remarks);
