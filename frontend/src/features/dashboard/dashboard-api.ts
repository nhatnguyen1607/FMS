export const roleLabels = {
  Dean: 'Trưởng khoa',
  ViceDean: 'Phó Trưởng khoa',
  DepartmentHead: 'Trưởng Bộ môn',
  Lecturer: 'Giảng viên',
  Secretary: 'Giáo vụ / Thư ký',
  Admin: 'Quản trị viên',
} as const;

export type DashboardRole = keyof typeof roleLabels;
export type Semester = 'all' | '1' | '2';
export type DashboardFilters = { academicYear: string; semester: Semester; departmentId?: string | null; scopeAssignmentId?: string };
export type DashboardScope = {
  role: DashboardRole;
  kind: 'faculty' | 'portfolio' | 'department' | 'personal' | 'system';
  label: string;
  portfolio?: 'training' | 'research' | null;
};
export type Department = { id: string; name: string; shortName: string };
export type Progress = { completed: number; target: number };
export type Rate = { count: number; total: number };
export type AcademicMetrics = {
  teachingHours?: Progress | null;
  indexedPublications?: Progress | null;
  onTimeGraduation?: Rate | null;
  studentWarning?: Rate | null;
};
export type OperationsMetrics = {
  apiStatus: 'operational' | 'degraded' | 'offline';
  lastSyncAt: string | null;
  reportJobsPending?: number;
  reportJobsFailed?: number;
};
export type DashboardSummary = {
  scope: DashboardScope;
  filters: DashboardFilters;
  academicYears: string[];
  departments: Department[];
  updatedAt: string | null;
  permissions: { viewApprovals: boolean; exportReports: boolean };
} & ({ kind: 'academic'; metrics: AcademicMetrics } | { kind: 'operations'; metrics: OperationsMetrics });

export type WorkloadRow = {
  id: string;
  name: string;
  teachingHours?: Progress | null;
  researchHours?: Progress | null;
};

export type WarningKind = 'overQuota' | 'highFailure' | 'signatureOverdue' | 'thesisOverdue' | 'labUnavailable';
export type EarlyWarning = {
  id: string;
  kind: WarningKind;
  severity: 'urgent' | 'attention';
  title: string;
  subject: string;
  departmentId: string;
  occurredAt: string;
  current: string;
  threshold: string;
  description: string;
};
export type PendingApproval = {
  id: string;
  title: string;
  category: string;
  submittedBy: string;
  departmentId: string;
  submittedAt: string;
  durationHours: number;
  description: string;
};

export type ReportFormat = 'xlsx' | 'pdf';
export type ReportRequest = { template: 'accreditation'; format: ReportFormat; filters: DashboardFilters };
export type ReportCell = string | number | null;
export type ReportSheet = { title: string; subtitle: string; rows: ReportCell[][] };
export type ReportJob = { id: string; format: ReportFormat } & (
  | { status: 'queued' | 'running' }
  | { status: 'failed'; message: string }
  | { status: 'ready'; artifact:
      | { kind: 'download'; fileName: string; url: string }
      | { kind: 'spreadsheet'; fileName: string; sheet: ReportSheet }
      | { kind: 'print'; sheet: ReportSheet } }
);

export interface DashboardGateway {
  getSummary(filters: DashboardFilters | null, signal: AbortSignal): Promise<DashboardSummary>;
  getWorkload(filters: DashboardFilters, signal: AbortSignal): Promise<WorkloadRow[]>;
  getWarnings(filters: DashboardFilters, signal: AbortSignal): Promise<EarlyWarning[]>;
  getApprovals(filters: DashboardFilters, signal: AbortSignal): Promise<PendingApproval[]>;
  generateReport(request: ReportRequest, signal: AbortSignal): Promise<ReportJob>;
  getReportJob(id: string, signal: AbortSignal): Promise<ReportJob>;
  approvePreview?(id: string): Promise<void>;
}

const root = '/api/v1';

function withFilters(path: string, filters: DashboardFilters | null) {
  if (!filters) return path;
  const query = new URLSearchParams({ academicYear: filters.academicYear, semester: filters.semester });
  if (filters.departmentId) query.set('departmentId', filters.departmentId);
  if (filters.scopeAssignmentId) query.set('scopeAssignmentId', filters.scopeAssignmentId);
  return `${path}?${query}`;
}

async function request<T>(path: string, signal: AbortSignal, body?: ReportRequest): Promise<T> {
  const unavailable = 'Không thể kết nối với dịch vụ báo cáo và điều hành.';
  const response = await fetch(`${root}${path}`, {
    signal,
    cache: 'no-store',
    ...(body && { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-FMS-Request': '1' }, body: JSON.stringify(body) }),
  }).catch(() => { signal.throwIfAborted(); throw new Error(unavailable); });
  if (response.status === 401) throw new Error('Phiên đăng nhập đã hết hạn. Hãy đăng xuất và đăng nhập lại.');
  if (response.status === 403) throw new Error('Tài khoản không có quyền xem dữ liệu hoặc thực hiện thao tác này.');
  if (response.status === 409) throw new Error('Phạm vi làm việc đã thay đổi. Tải lại trang để cập nhật.');
  if (!response.ok) throw new Error(unavailable);
  return response.json().catch(() => { signal.throwIfAborted(); throw new Error('Dịch vụ trả về dữ liệu không hợp lệ. Vui lòng thử lại.'); });
}

export const dashboardHttpGateway: DashboardGateway = {
  getSummary: (filters, signal) => request(withFilters('/dashboard/summary', filters), signal),
  getWorkload: (filters, signal) => request(withFilters('/dashboard/workload-by-department', filters), signal),
  getWarnings: (filters, signal) => request(withFilters('/dashboard/early-warnings', filters), signal),
  getApprovals: (filters, signal) => request(withFilters('/dashboard/pending-approvals', filters), signal),
  generateReport: (body, signal) => request('/reports/generate', signal, body),
  getReportJob: (id, signal) => request(`/reports/jobs/${encodeURIComponent(id)}`, signal),
};
