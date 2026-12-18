namespace LoanPortal.Domain.Common;

/// <summary>
/// Raised when a business rule is violated (e.g. assigning the same officer twice,
/// paying more than the outstanding balance). The API maps it to HTTP 422.
/// </summary>
public sealed class DomainException(string message) : Exception(message);
