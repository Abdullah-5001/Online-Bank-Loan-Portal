namespace LoanPortal.Domain.Enums;

/// <summary>Human-readable labels used in API responses and timeline entries.</summary>
public static class EnumText
{
    public static string Label(this KiborTenor tenor) => tenor switch
    {
        KiborTenor.OneWeek => "1 Week",
        KiborTenor.OneMonth => "1 Month",
        KiborTenor.ThreeMonths => "3 Months",
        KiborTenor.SixMonths => "6 Months",
        KiborTenor.NineMonths => "9 Months",
        KiborTenor.OneYear => "1 Year",
        _ => tenor.ToString()
    };

    public static string Label(this LoanCategory category) => category switch
    {
        LoanCategory.BusinessAssets => "Business Assets",
        _ => category.ToString()
    };

    public static string Label(this ApplicationStatus status) => status switch
    {
        ApplicationStatus.UnderReview => "Under Review",
        ApplicationStatus.RequiresRevision => "Requires Revision",
        _ => status.ToString()
    };

    public static string Label(this OfficerDecision decision) => decision switch
    {
        OfficerDecision.RequiresRevision => "Requires Revision",
        _ => decision.ToString()
    };

    public static string Label(this DocumentType type) => type switch
    {
        DocumentType.IdentityCard => "CNIC / Identity Card",
        DocumentType.FinancialStatement => "Bank / Financial Statement",
        DocumentType.BusinessRegistration => "Business Registration",
        DocumentType.PropertyDeed => "Property Deed",
        DocumentType.RepaymentReceipt => "Repayment Receipt",
        DocumentType.SalarySlip => "Salary Slip",
        _ => "Other"
    };

    public static string Label(this UserRole role) => role switch
    {
        UserRole.LoanOfficer => "Loan Officer",
        UserRole.Administrator => "Bank Administrator",
        _ => role.ToString()
    };
}
