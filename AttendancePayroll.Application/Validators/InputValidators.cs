using System.Text.RegularExpressions;
using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Application.Validators;

public static partial class InputValidators
{
    [GeneratedRegex(@"^[a-zA-Z0-9._-]{3,50}$", RegexOptions.Compiled)]
    private static partial Regex UsernameRegex();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^[0-9+\-\s()]{7,20}$", RegexOptions.Compiled)]
    private static partial Regex MobileRegex();

    public static List<string> ValidateUsername(string? username)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(username))
        {
            errors.Add("Username is required.");
            return errors;
        }

        var trimmed = username.Trim();
        if (!UsernameRegex().IsMatch(trimmed))
        {
            errors.Add("Username must be 3–50 characters and contain only letters, digits, dots, underscores, or hyphens.");
        }

        return errors;
    }

    public static List<string> ValidateFullName(string? fullName)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            errors.Add("Full name is required.");
        }
        else if (fullName.Trim().Length < 2 || fullName.Trim().Length > 150)
        {
            errors.Add("Full name must be between 2 and 150 characters.");
        }
        return errors;
    }

    public static List<string> ValidateEmail(string? email)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(email))
        {
            errors.Add("Email address is required.");
        }
        else if (email.Trim().Length > 200 || !EmailRegex().IsMatch(email.Trim()))
        {
            errors.Add("A valid email address is required.");
        }
        return errors;
    }

    public static List<string> ValidateMobile(string? mobile)
    {
        var errors = new List<string>();
        if (!string.IsNullOrWhiteSpace(mobile) && !MobileRegex().IsMatch(mobile.Trim()))
        {
            errors.Add("Mobile number format is invalid.");
        }
        return errors;
    }

    public static List<string> ValidatePassword(string? password, PasswordPolicyDto policy)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(password))
        {
            errors.Add("Password is required.");
            return errors;
        }

        if (password.Length < policy.MinLength)
            errors.Add($"Password must be at least {policy.MinLength} characters long.");

        if (policy.RequireUppercase && !password.Any(char.IsUpper))
            errors.Add("Password must contain at least one uppercase letter.");

        if (policy.RequireLowercase && !password.Any(char.IsLower))
            errors.Add("Password must contain at least one lowercase letter.");

        if (policy.RequireDigit && !password.Any(char.IsDigit))
            errors.Add("Password must contain at least one digit.");

        if (policy.RequireSpecialChar && !password.Any(ch => !char.IsLetterOrDigit(ch)))
            errors.Add("Password must contain at least one special character.");

        return errors;
    }

    public static List<string> ValidateRoleName(string? name)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add("Role name is required.");
        }
        else if (name.Trim().Length < 2 || name.Trim().Length > 100)
        {
            errors.Add("Role name must be between 2 and 100 characters.");
        }
        return errors;
    }
}
