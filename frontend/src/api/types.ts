// Types mirror the ASP.NET Core DTOs (System.Text.Json, camelCase, enums as strings).

export type Role = 'Customer' | 'LoanOfficer' | 'Administrator';
export type ApplicationStatus = 'Pending' | 'UnderReview' | 'Approved' | 'Rejected' | 'RequiresRevision' | 'Closed';
export type OfficerDecision = 'Pending' | 'Approve' | 'Reject' | 'RequiresRevision';
export type DocumentType = 'IdentityCard' | 'FinancialStatement' | 'BusinessRegistration' | 'PropertyDeed' | 'RepaymentReceipt' | 'SalarySlip' | 'Other';
export type KiborTenor = 'OneWeek' | 'OneMonth' | 'ThreeMonths' | 'SixMonths' | 'NineMonths' | 'OneYear';
export type LoanCategory = 'Car' | 'Bike' | 'House' | 'Property' | 'BusinessAssets' | 'Monetary';

export interface UserProfile {
  id: string;
  fullName: string;
  email: string;
  phoneNumber: string;
  nationalIdNumber: string;
  role: Role;
  roleLabel: string;
  homeAddress?: string | null;
  city?: string | null;
  residencyStatus?: string | null;
  employerName?: string | null;
  businessName?: string | null;
  businessType?: string | null;
  createdAt: string;
  lastLoginAt?: string | null;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  user: UserProfile;
}

export interface KiborRate {
  tenor: KiborTenor;
  tenorLabel: string;
  bid: number;
  offer: number;
  mid: number;
  changeBps: number | null;
}

export interface KiborSheet {
  effectiveDate: string | null;
  source: string;
  rates: KiborRate[];
  ageDays?: number | null;
  isStale?: boolean;
}

export interface SystemStatus {
  status: 'ok' | 'degraded' | 'unavailable';
  databaseReachable: boolean;
  activeProducts: number;
  kiborEffectiveDate: string | null;
  kiborStale: boolean;
  environment: string;
  issues: string[];
  checkedAtUtc: string;
}

export interface TenureOption {
  months: number;
  monthlyInstallment: number;
  totalInterest: number;
  totalPayable: number;
  isAffordable: boolean;
  isSelected: boolean;
}

export interface YearBreakdown {
  year: number;
  principalPaid: number;
  interestPaid: number;
  closingBalance: number;
}

export interface KiborHistoryPoint {
  date: string;
  tenor: KiborTenor;
  bid: number;
  offer: number;
}

export interface LoanProduct {
  id: string;
  name: string;
  description: string;
  category: LoanCategory;
  categoryLabel: string;
  kiborTenor: KiborTenor;
  kiborTenorLabel: string;
  kiborRate: number;
  kiborEffectiveDate: string | null;
  spread: number;
  annualRate: number;
  minAmount: number;
  maxAmount: number;
  minTenureMonths: number;
  maxTenureMonths: number;
  processingFeePercent: number;
  isActive: boolean;
}

export interface SaveProductRequest {
  name: string;
  description: string;
  category: LoanCategory;
  kiborTenor: KiborTenor;
  spread: number;
  minAmount: number;
  maxAmount: number;
  minTenureMonths: number;
  maxTenureMonths: number;
  processingFeePercent: number;
  isActive: boolean;
}

export interface InstallmentRow {
  month: number;
  installment: number;
  interest: number;
  principal: number;
  closingBalance: number;
}

export interface Schedule {
  principal: number;
  annualRate: number;
  tenureMonths: number;
  monthlyInstallment: number;
  totalInterest: number;
  totalPayable: number;
  rows: InstallmentRow[];
}

export interface EligibilityRequest {
  loanProductId: string;
  requestedAmount: number;
  tenureMonths: number;
  monthlySalary: number;
  monthlyBusinessProfit: number;
  existingMonthlyObligations: number;
}

export interface EligibilityResult {
  isEligible: boolean;
  outcome: string;
  message: string;
  kiborTenor: string;
  kiborRate: number;
  kiborEffectiveDate: string;
  spread: number;
  annualRate: number;
  qualifyingMonthlyIncome: number;
  maxAllowedInstallment: number;
  maxEligibleAmount: number;
  monthlyInstallment: number;
  totalInterest: number;
  totalPayable: number;
  processingFee: number;
  debtBurdenRatioPercent: number;
  debtBurdenLimitPercent: number;
  tenureOptions: TenureOption[];
  yearlyBreakdown: YearBreakdown[];
  suggestedTenureMonths: number | null;
  suggestedAmount: number | null;
}

export interface ApplicationSummary {
  id: string;
  referenceNumber: string;
  customerId: string;
  customerName: string;
  productName: string;
  category: LoanCategory;
  categoryLabel: string;
  requestedAmount: number;
  tenureMonths: number;
  annualInterestRate: number;
  monthlyInstallment: number;
  totalPayable: number;
  totalPaid: number;
  outstandingBalance: number;
  debtBurdenRatio: number;
  status: ApplicationStatus;
  statusLabel: string;
  submittedAt: string;
  updatedAt?: string | null;
  myDecision?: OfficerDecision | null;
  reviewers: string[];
}

export interface CustomerSnapshot {
  id: string;
  fullName: string;
  email: string;
  phoneNumber: string;
  nationalIdNumber: string;
  city?: string | null;
  homeAddress?: string | null;
  residencyStatus?: string | null;
  employerName?: string | null;
  businessName?: string | null;
  businessType?: string | null;
}

export interface Review {
  slot: number;
  officerName?: string | null;
  decision: OfficerDecision | 'Submitted';
  decisionLabel: string;
  comments?: string | null;
  decidedAt?: string | null;
  isCurrentUser: boolean;
}

export interface DocumentInfo {
  id: string;
  originalFileName: string;
  contentType: string;
  sizeBytes: number;
  documentType: DocumentType;
  documentTypeLabel: string;
  uploadedAt: string;
}

export interface Payment {
  id: string;
  amountPaid: number;
  paymentDate: string;
  transactionReference: string;
  receiptDocumentId: string;
  recordedAt: string;
}

export interface TimelineEvent {
  type: string;
  description: string;
  actorName: string;
  occurredAt: string;
}

export interface ApplicationDetail {
  summary: ApplicationSummary;
  customer?: CustomerSnapshot | null;
  purpose?: string | null;
  monthlySalary: number;
  monthlyBusinessProfit: number;
  existingMonthlyObligations: number;
  qualifyingMonthlyIncome: number;
  maxEligibleAmount: number;
  kiborTenor: string;
  kiborRate: number;
  kiborEffectiveDate: string;
  spread: number;
  processingFee: number;
  totalInterest: number;
  decidedAt?: string | null;
  reviews: Review[];
  documents: DocumentInfo[];
  payments: Payment[];
  timeline: TimelineEvent[];
  permissions: { canAssign: boolean; canDecide: boolean; canResubmit: boolean; canRecordPayment: boolean };
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface UserSummary {
  id: string;
  fullName: string;
  email: string;
  phoneNumber: string;
  nationalIdNumber: string;
  role: Role;
  roleLabel: string;
  isActive: boolean;
  city?: string | null;
  createdAt: string;
  lastLoginAt?: string | null;
}

export interface OfficerWorkload {
  id: string;
  fullName: string;
  email: string;
  activeReviews: number;
}

export interface LedgerEntry {
  id: string;
  loanApplicationId: string;
  loanReferenceNumber: string;
  customerName: string;
  productName: string;
  amountPaid: number;
  paymentDate: string;
  transactionReference: string;
  receiptDocumentId: string;
  receiptFileName: string;
  recordedAt: string;
}

export interface Ledger {
  entries: LedgerEntry[];
  totalAmount: number;
  count: number;
}

export interface AdminDashboard {
  totalApplications: number;
  awaitingAssignment: number;
  underReview: number;
  activeLoans: number;
  approvedPrincipal: number;
  outstandingPortfolio: number;
  collectedThisMonth: number;
  approvalRatePercent: number;
  statusBreakdown: { status: ApplicationStatus; label: string; count: number }[];
  recentActivity: { applicationId: string; type: string; description: string; actorName: string; occurredAt: string }[];
  kibor: KiborSheet;
}

export interface RegisterRequest {
  fullName: string;
  nationalIdNumber: string;
  email: string;
  phoneNumber: string;
  password: string;
  homeAddress: string;
  city: string;
  residencyStatus: string;
  employerName?: string;
  businessName?: string;
  businessType?: string;
  businessRegistrationNo?: string;
}
