namespace AttendancePayroll.Application.Interfaces;

/// <summary>
/// Encrypts and decrypts sensitive personal, banking, and biometric credential values at rest.
/// </summary>
public interface ISensitiveDataProtector
{
    string? Protect(string? plaintext);
    string? Unprotect(string? ciphertext);
    string Mask(string? value, int visibleTail = 4);
}
