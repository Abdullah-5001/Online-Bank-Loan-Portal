using LoanPortal.Domain.Common;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Domain.Entities;

/// <summary>One of exactly two verification slots on an application (FR-4.2).</summary>
public class OfficerAssignment : Entity
{
    private OfficerAssignment() { }

    internal OfficerAssignment(Guid loanApplicationId, Guid loanOfficerId, int slot, Guid assignedByUserId, DateTime nowUtc)
    {
        LoanApplicationId = loanApplicationId;
        LoanOfficerId = loanOfficerId;
        Slot = slot;
        AssignedByUserId = assignedByUserId;
        AssignedAt = nowUtc;
        Decision = OfficerDecision.Pending;
    }

    public Guid LoanApplicationId { get; private set; }
    public Guid LoanOfficerId { get; private set; }
    public User? LoanOfficer { get; private set; }
    public int Slot { get; private set; }
    public OfficerDecision Decision { get; private set; }
    public string? Comments { get; private set; }
    public Guid AssignedByUserId { get; private set; }
    public DateTime AssignedAt { get; private set; }
    public DateTime? DecidedAt { get; private set; }

    internal void Decide(OfficerDecision decision, string? comments, DateTime nowUtc)
    {
        Decision = decision;
        Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
        DecidedAt = nowUtc;
    }

    internal void ResetForNewRound()
    {
        Decision = OfficerDecision.Pending;
        DecidedAt = null;
    }
}
