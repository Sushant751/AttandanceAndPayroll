namespace AttendancePayroll.Domain.Exceptions;

public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
    public DomainException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed class UnauthorizedOperationException : DomainException
{
    public string? RequiredPermission { get; }

    public UnauthorizedOperationException(string message, string? requiredPermission = null)
        : base(message)
    {
        RequiredPermission = requiredPermission;
    }
}

public sealed class ValidationException : DomainException
{
    public IReadOnlyList<string> Errors { get; }

    public ValidationException(string message) : base(message)
    {
        Errors = [message];
    }

    public ValidationException(IEnumerable<string> errors)
        : base(string.Join(Environment.NewLine, errors))
    {
        Errors = errors.ToList();
    }
}

public sealed class EntityNotFoundException : DomainException
{
    public EntityNotFoundException(string entityName, object key)
        : base($"{entityName} with identifier '{key}' was not found.")
    {
    }
}

public sealed class ConcurrencyException : DomainException
{
    public ConcurrencyException(string message) : base(message) { }
}
