using LoanPortal.Application.Common;
using LoanPortal.Domain.Entities;
using LoanPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LoanPortal.UnitTests.Infrastructure;

public sealed class DeploymentSafetyTests
{
    [Fact]
    public void RefreshRevocationUsesOptimisticConcurrency()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=test;Password=test")
            .Options;
        using var db = new AppDbContext(options);
        var property = db.Model.FindEntityType(typeof(RefreshToken))!.FindProperty(nameof(RefreshToken.RevokedAt))!;
        Assert.True(property.IsConcurrencyToken);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void PasswordsOverBcryptByteLimitAreRejected()
    {
        new Validator().Password("ValidPass1!").ThrowIfInvalid();
        Assert.Throws<ValidationException>(() => new Validator().Password("ValidPass1!" + new string('é', 32)).ThrowIfInvalid());
    }
}