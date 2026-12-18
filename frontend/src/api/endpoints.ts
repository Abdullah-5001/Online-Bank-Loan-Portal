import { http, query } from './client';
import type {
  AdminDashboard, ApplicationDetail, ApplicationStatus, ApplicationSummary, AuthResponse, DocumentInfo, DocumentType,
  EligibilityRequest, EligibilityResult, KiborHistoryPoint, KiborSheet, KiborTenor, Ledger, LoanProduct, OfficerDecision,
  OfficerWorkload, Paged, RegisterRequest, Role, SaveProductRequest, Schedule, SystemStatus, UserProfile, UserSummary,
} from './types';

export const systemApi = {
  status: () => http.get<SystemStatus>('/system/status'),
};

export const authApi = {
  login: (email: string, password: string) => http.post<AuthResponse>('/auth/login', { email, password }),
  register: (data: RegisterRequest) => http.post<UserProfile>('/auth/register', data),
  logout: () => http.post<void>('/auth/logout'),
  me: () => http.get<UserProfile>('/auth/me'),
  changePassword: (currentPassword: string, newPassword: string) => http.post<void>('/auth/change-password', { currentPassword, newPassword }),
};

export const kiborApi = {
  current: () => http.get<KiborSheet>('/kibor/current'),
  history: (days = 180, tenor?: KiborTenor) => http.get<KiborHistoryPoint[]>(`/kibor/history${query({ days, tenor })}`),
  publish: (effectiveDate: string, source: string, rates: { tenor: KiborTenor; bid: number; offer: number }[]) =>
    http.post<KiborSheet>('/kibor/sheets', { effectiveDate, source, rates }),
};

export const productApi = {
  list: (includeInactive = false) => http.get<LoanProduct[]>(`/products${query({ includeInactive })}`),
  get: (id: string) => http.get<LoanProduct>(`/products/${id}`),
  schedule: (id: string, amount: number, tenureMonths: number) => http.get<Schedule>(`/products/${id}/schedule${query({ amount, tenureMonths })}`),
  create: (data: SaveProductRequest) => http.post<LoanProduct>('/products', data),
  update: (id: string, data: SaveProductRequest) => http.put<LoanProduct>(`/products/${id}`, data),
  remove: (id: string) => http.delete<{ deleted: boolean; deactivated: boolean; message: string }>(`/products/${id}`),
};

export const eligibilityApi = {
  assess: (data: EligibilityRequest) => http.post<EligibilityResult>('/eligibility/assess', data),
};

export const applicationApi = {
  submit: (data: EligibilityRequest & { purpose?: string; documentIds: string[] }) =>
    http.post<ApplicationDetail>('/applications', { ...data, tenureMonths: data.tenureMonths }),
  mine: () => http.get<ApplicationSummary[]>('/applications/my'),
  assigned: () => http.get<ApplicationSummary[]>('/applications/assigned'),
  list: (status?: ApplicationStatus, search?: string, page = 1, pageSize = 20) =>
    http.get<Paged<ApplicationSummary>>(`/applications${query({ status, search, page, pageSize })}`),
  get: (id: string) => http.get<ApplicationDetail>(`/applications/${id}`),
  schedule: (id: string) => http.get<Schedule>(`/applications/${id}/schedule`),
  assign: (id: string, officer1Id: string, officer2Id: string) => http.post<ApplicationDetail>(`/applications/${id}/assign`, { officer1Id, officer2Id }),
  decide: (id: string, decision: OfficerDecision, comments: string) => http.post<ApplicationDetail>(`/applications/${id}/decision`, { decision, comments }),
  resubmit: (id: string, documentIds: string[], note: string) => http.post<ApplicationDetail>(`/applications/${id}/resubmit`, { documentIds, note }),
  pay: (id: string, amountPaid: number, paymentDate: string, transactionReference: string, receiptDocumentId: string) =>
    http.post<ApplicationDetail>(`/applications/${id}/payments`, { amountPaid, paymentDate, transactionReference, receiptDocumentId }),
};

export const documentApi = {
  upload: (file: File, documentType: DocumentType) => {
    const form = new FormData();
    form.append('file', file);
    form.append('documentType', documentType);
    return http.upload<DocumentInfo>('/documents', form);
  },
  blob: (id: string) => http.blob(`/documents/${id}?inline=true`),
};

export const paymentApi = {
  ledger: (params: { applicationId?: string; from?: string; to?: string; search?: string } = {}) => http.get<Ledger>(`/payments${query(params)}`),
};

export const userApi = {
  list: (role?: Role, search?: string, page = 1, pageSize = 50) => http.get<Paged<UserSummary>>(`/users${query({ role, search, page, pageSize })}`),
  officers: () => http.get<OfficerWorkload[]>('/users/officers'),
  createStaff: (data: { fullName: string; nationalIdNumber: string; email: string; phoneNumber: string; temporaryPassword: string; role: Role }) =>
    http.post<UserSummary>('/users/staff', data),
  setStatus: (id: string, isActive: boolean) => http.patch<UserSummary>(`/users/${id}/status`, { isActive }),
  setRole: (id: string, role: Role) => http.patch<UserSummary>(`/users/${id}/role`, { role }),
};

export const dashboardApi = {
  admin: () => http.get<AdminDashboard>('/dashboard/admin'),
};
