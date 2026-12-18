namespace LoanPortal.Application.Common;

/// <summary>Base type for expected application errors. The API maps each subtype to an HTTP status (RFC 7807).</summary>
public abstract class AppException(string message) : Exception(message);

/// <summary>400 — one or more input fields are invalid.</summary>
public sealed class ValidationException(IReadOnlyDictionary<string, string[]> errors)
    : AppException("One or more fields are invalid.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;

    public static ValidationException For(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });
}

/// <summary>401 — credentials or session are not valid.</summary>
public sealed class AuthenticationFailedException(string message) : AppException(message);

/// <summary>403 — authenticated but not allowed.</summary>
public sealed class ForbiddenException(string message = "You do not have access to this resource.") : AppException(message);

/// <summary>404 — the resource does not exist (or must not be revealed).</summary>
public sealed class NotFoundException(string resource, object key) : AppException($"{resource} '{key}' was not found.");

/// <summary>409 — duplicate value or concurrent modification.</summary>
public sealed class ConflictException(string message) : AppException(message);

/// <summary>423 — account temporarily locked after repeated failed logins.</summary>
public sealed class AccountLockedException(DateTime lockedUntilUtc)
    : AppException("Too many failed sign-in attempts. Your account is temporarily locked.")
{
    public DateTime LockedUntilUtc { get; } = lockedUntilUtc;
}
