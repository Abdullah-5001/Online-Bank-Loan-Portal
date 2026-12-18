namespace LoanPortal.Domain.Enums;

public enum UserRole
{
    Customer = 1,
    LoanOfficer = 2,
    Administrator = 3
}

public enum LoanCategory
{
    Car = 1,
    Bike = 2,
    House = 3,
    Property = 4,
    BusinessAssets = 5,
    Monetary = 6
}

/// <summary>Loan application life-cycle (see the Week 4 state machine).</summary>
public enum ApplicationStatus
{
    Pending = 1,
    UnderReview = 2,
    Approved = 3,
    Rejected = 4,
    RequiresRevision = 5,
    Closed = 6
}

public enum OfficerDecision
{
    Pending = 0,
    Approve = 1,
    Reject = 2,
    RequiresRevision = 3
}

public enum DocumentType
{
    IdentityCard = 1,
    FinancialStatement = 2,
    BusinessRegistration = 3,
    PropertyDeed = 4,
    RepaymentReceipt = 5,
    SalarySlip = 6,
    Other = 7
}

/// <summary>KIBOR tenors published daily by the State Bank of Pakistan.</summary>
public enum KiborTenor
{
    OneWeek = 1,
    OneMonth = 2,
    ThreeMonths = 3,
    SixMonths = 4,
    NineMonths = 5,
    OneYear = 6
}

public enum ApplicationEventType
{
    Submitted = 1,
    OfficersAssigned = 2,
    OfficerDecisionRecorded = 3,
    StatusChanged = 4,
    Resubmitted = 5,
    PaymentRecorded = 6,
    LoanClosed = 7
}
