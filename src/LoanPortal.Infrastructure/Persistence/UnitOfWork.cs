using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LoanPortal.Infrastructure.Persistence;

internal sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This record was changed by someone else. Please reload and try again.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
        {
            // Unique index violation — the database is the final guard (e.g. duplicate officer, CNIC, transaction reference).
            throw new ConflictException(UniqueConstraintMessages.For(pg.ConstraintName ?? pg.MessageText));
        }
    }
}

internal static class UniqueConstraintMessages
{
    public static string For(string sqlMessage) => sqlMessage switch
    {
        var m when m.Contains("IX_Users_Email") => "An account with this email already exists.",
        var m when m.Contains("IX_Users_NationalIdNumber") => "An account with this CNIC already exists.",
        var m when m.Contains("IX_OfficerAssignments") => "This officer assignment conflicts with an existing one.",
        var m when m.Contains("IX_PaymentLogs_LoanApplicationId_TransactionReference") => "This transaction reference has already been recorded.",
        var m when m.Contains("IX_KiborRates") => "A KIBOR sheet for this date already exists.",
        _ => "A record with the same unique value already exists."
    };
}
