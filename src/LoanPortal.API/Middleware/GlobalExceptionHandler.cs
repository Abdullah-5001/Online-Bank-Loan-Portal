using System.Security.Cryptography;
using LoanPortal.Application.Common;
using LoanPortal.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LoanPortal.API.Middleware;

/// <summary>
/// Converts every exception into an RFC 7807 problem response. Expected errors carry a helpful message;
/// unexpected ones return a generic message plus a traceId — stack traces are never sent to clients.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title, detail) = exception switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "Validation failed", "One or more fields are invalid."),
            AuthenticationFailedException e => (StatusCodes.Status401Unauthorized, "Authentication failed", e.Message),
            ForbiddenException e => (StatusCodes.Status403Forbidden, "Forbidden", e.Message),
            NotFoundException => (StatusCodes.Status404NotFound, "Not found", "The requested resource was not found."),
            ConflictException e => (StatusCodes.Status409Conflict, "Conflict", e.Message),
            DomainException e => (StatusCodes.Status422UnprocessableEntity, "Business rule violated", e.Message),
            AccountLockedException e => (StatusCodes.Status423Locked, "Account locked", e.Message),
            BadHttpRequestException { StatusCode: 413 } => (StatusCodes.Status413PayloadTooLarge, "Payload too large", "The uploaded file is too large."),
            BadHttpRequestException e => (StatusCodes.Status400BadRequest, "Bad request", e.Message),
            FileNotFoundException or CryptographicException => (StatusCodes.Status500InternalServerError, "Document unavailable", "The document could not be retrieved securely."),
            OperationCanceledException => (499, "Request cancelled", "The request was cancelled."),
            _ => (StatusCodes.Status500InternalServerError, "Server error", "An unexpected error occurred. Please try again later.")
        };

        if (status >= 500) logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        else logger.LogInformation("Request failed with {Status}: {Message}", status, exception.Message);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = context.TraceIdentifier;
        if (exception is ValidationException v) problem.Extensions["errors"] = v.Errors;
        if (exception is AccountLockedException locked) problem.Extensions["lockedUntil"] = locked.LockedUntilUtc;

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem, Exception = exception });
    }
}
