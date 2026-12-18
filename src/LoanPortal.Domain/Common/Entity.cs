namespace LoanPortal.Domain.Common;

/// <summary>Base type for every aggregate and entity: a non-guessable GUID identity and a UTC creation stamp.</summary>
public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; protected set; } = DateTime.UtcNow;

    /// <summary>Allows the seeder to create history with past timestamps.</summary>
    public void SetCreatedAt(DateTime createdAtUtc) => CreatedAt = createdAtUtc;
}
