using LoanPortal.Domain.Common;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Domain.Entities;

/// <summary>Audit / timeline entry shown on the application tracker (UC-12).</summary>
public class ApplicationEvent : Entity
{
    private ApplicationEvent() { }

    internal ApplicationEvent(Guid loanApplicationId, ApplicationEventType type, string description, Guid? actorUserId, string actorName, DateTime nowUtc)
    {
        LoanApplicationId = loanApplicationId;
        Type = type;
        Description = description;
        ActorUserId = actorUserId;
        ActorName = actorName;
        OccurredAt = nowUtc;
        CreatedAt = nowUtc;
    }

    public Guid LoanApplicationId { get; private set; }
    public ApplicationEventType Type { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public Guid? ActorUserId { get; private set; }
    public string ActorName { get; private set; } = string.Empty;
    public DateTime OccurredAt { get; private set; }
}
