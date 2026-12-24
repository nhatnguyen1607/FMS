import type { Role } from '../../shared/roles';
import type {
  AcademicMetrics, DashboardFilters, DashboardGateway, DashboardScope, DashboardSummary, Department,
  EarlyWarning, PendingApproval, Progress, ReportJob, ReportRequest, ReportSheet, WorkloadRow,
} from './dashboard-api';
import { dateTimeText, numberText, percentText, progressText, rateText, semesterLabels, warningLabels } from './dashboard-format';

const departments: Department[] = [
  { id: 'cnpm', name: 'Công nghệ phần mềm', shortName: 'Công nghệ phần mềm' },
  { id: 'httt', name: 'Hệ thống thông tin', shortName: 'Hệ thống thông tin' },
  { id: 'mang', name: 'Mạng và an toàn thông tin', shortName: 'Mạng và an toàn thông tin' },
];

const roles: Record<Role, { scope: DashboardScope; userName: string }> = {
  Dean: { scope: { role: 'Dean', kind: 'faculty', label: 'Toàn khoa' }, userName: 'Nguyễn Minh Anh' },
  ViceDean: { scope: { role: 'ViceDean', kind: 'portfolio', label: 'Lĩnh vực đào tạo', portfolio: 'training' }, userName: 'Trần Thu Hà' },
  DepartmentHead: { scope: { role: 'DepartmentHead', kind: 'department', label: 'Bộ môn Công nghệ phần mềm' }, userName: 'Phạm Quang Minh' },
  Lecturer: { scope: { role: 'Lecturer', kind: 'personal', label: 'Dữ liệu cá nhân' }, userName: 'Lê Hoàng Nam' },
  Secretary: { scope: { role: 'Secretary', kind: 'faculty', label: 'Toàn khoa' }, userName: 'Võ Thị Thanh' },
  Admin: { scope: { role: 'Admin', kind: 'system', label: 'Vận hành hệ thống' }, userName: 'Đặng Nhật Linh' },
};

type Term = { teaching: [number, number]; research: [number, number]; papers: [number, number]; graduation: [number, number]; academicWarning: [number, number] };
const terms: Record<string, Term[]> = {
  '2026-2027:1': [
    { teaching: [1680, 1920], research: [930, 1200], papers: [9, 12], graduation: [101, 112], academicWarning: [12, 240] },
    { teaching: [1520, 1760], research: [1080, 1200], papers: [12, 14], graduation: [85, 97], academicWarning: [17, 210] },
    { teaching: [980, 1280], research: [460, 750], papers: [4, 8], graduation: [62, 73], academicWarning: [15, 152] },
  ],
  '2025-2026:1': [
    { teaching: [1760, 1810], research: [984, 1080], papers: [10, 12], graduation: [91, 108], academicWarning: [14, 224] },
    { teaching: [1642, 1680], research: [1078, 1150], papers: [11, 13], graduation: [84, 92], academicWarning: [14, 201] },
    { teaching: [1190, 1250], research: [685, 720], papers: [7, 8], graduation: [52, 65], academicWarning: [12, 143] },
  ],
  '2025-2026:2': [
    { teaching: [1810, 1810], research: [1120, 1080], papers: [13, 12], graduation: [104, 113], academicWarning: [13, 226] },
    { teaching: [1699, 1680], research: [1210, 1150], papers: [14, 13], graduation: [88, 96], academicWarning: [11, 205] },
    { teaching: [1250, 1250], research: [730, 720], papers: [10, 8], graduation: [61, 69], academicWarning: [11, 145] },
  ],
};

const personalTerms: Record<string, Term> = {
  '2026-2027:1': { teaching: [252, 160], research: [48, 80], papers: [1, 2], graduation: [0, 0], academicWarning: [0, 0] },
  '2025-2026:1': { teaching: [157, 160], research: [67, 80], papers: [1, 2], graduation: [0, 0], academicWarning: [0, 0] },
  '2025-2026:2': { teaching: [164, 160], research: [89, 80], papers: [2, 2], graduation: [0, 0], academicWarning: [0, 0] },
};

type WarningFixture = Omit<EarlyWarning, 'current' | 'threshold'> & { actual: number; limit: number; unit: string; own?: boolean };
const warningFixtures: WarningFixture[] = [
  { id: 'w-signature', kind: 'signatureOverdue', severity: 'urgent', title: 'Hồ sơ chờ ký quá 48 giờ', subject: 'HS-026 · Đề nghị mở lớp học phần', departmentId: 'cnpm', occurredAt: '2026-12-04T09:00:00+07:00', actual: 61, limit: 48, unit: ' giờ', description: 'Hồ sơ đề nghị mở lớp học phần đã được chuyển đến người có thẩm quyền ký. Kiểm tra hồ sơ và nhắc người xử lý.' },
  { id: 'w-failure', kind: 'highFailure', severity: 'urgent', title: 'Tỷ lệ không đạt vượt 30%', subject: 'CTDL201 · Cấu trúc dữ liệu và giải thuật', departmentId: 'httt', occurredAt: '2026-12-04T08:10:00+07:00', actual: 34.7, limit: 30, unit: '%', description: 'Tỷ lệ sinh viên không đạt vượt ngưỡng theo dõi. Đối chiếu kết quả học phần với giảng viên phụ trách.' },
  { id: 'w-quota', kind: 'overQuota', severity: 'urgent', title: 'Giờ giảng vượt 150% định mức', subject: 'Lê Hoàng Nam · Giảng dạy học kỳ 1', departmentId: 'cnpm', occurredAt: '2026-12-03T14:00:00+07:00', actual: 157.5, limit: 150, unit: '%', own: true, description: 'Giờ giảng ghi nhận đạt 252 giờ trên định mức 160 giờ. Kiểm tra phân công và điều chỉnh tải giảng dạy nếu cần.' },
  { id: 'w-thesis', kind: 'thesisOverdue', severity: 'attention', title: 'Đồ án chưa cập nhật tiến độ', subject: 'DA-107 · Theo dõi tiến độ đồ án', departmentId: 'mang', occurredAt: '2026-12-02T15:30:00+07:00', actual: 5, limit: 0, unit: ' ngày', description: 'Mốc báo cáo tiến độ đã qua 5 ngày. Kiểm tra tình trạng với giảng viên hướng dẫn.' },
  { id: 'w-lab', kind: 'labUnavailable', severity: 'attention', title: 'Phòng Lab cần xử lý thiết bị', subject: 'LAB-203 · Thực hành hệ thống nhúng', departmentId: 'mang', occurredAt: '2026-12-02T11:20:00+07:00', actual: 4, limit: 0, unit: ' máy', description: 'Bốn máy thực hành được báo lỗi. Kiểm tra thiết bị trước buổi thực hành tiếp theo.' },
  { id: 'w-quota-threshold', kind: 'overQuota', severity: 'attention', title: 'Đã chạm định mức cảnh báo', subject: 'Phân công học kỳ 1', departmentId: 'httt', occurredAt: '2026-12-01T09:00:00+07:00', actual: 150, limit: 150, unit: '%', description: 'Giá trị đúng bằng ngưỡng.' },
  { id: 'w-failure-threshold', kind: 'highFailure', severity: 'attention', title: 'Đã chạm ngưỡng không đạt', subject: 'Lớp học phần mẫu', departmentId: 'cnpm', occurredAt: '2026-12-01T09:00:00+07:00', actual: 30, limit: 30, unit: '%', description: 'Giá trị đúng bằng ngưỡng.' },
  { id: 'w-signature-threshold', kind: 'signatureOverdue', severity: 'attention', title: 'Đã chạm thời gian chờ ký', subject: 'Hồ sơ mẫu', departmentId: 'mang', occurredAt: '2026-12-01T09:00:00+07:00', actual: 48, limit: 48, unit: ' giờ', description: 'Giá trị đúng bằng ngưỡng.' },
];

const approvals: PendingApproval[] = [
  { id: 'HS-026', title: 'Đề nghị mở lớp học phần', category: 'Phân công giảng dạy', submittedBy: 'Nguyễn Thị Hương', departmentId: 'cnpm', submittedAt: '2026-12-02T02:00:00+07:00', durationHours: 61, description: 'Đề nghị mở thêm một lớp thực hành Lập trình hướng đối tượng trong học kỳ 1.' },
  { id: 'HS-031', title: 'Xác nhận điều chỉnh giờ giảng', category: 'Khối lượng giảng dạy', submittedBy: 'Trần Quang Huy', departmentId: 'httt', submittedAt: '2026-12-04T01:00:00+07:00', durationHours: 14, description: 'Xác nhận số giờ giảng sau khi thay đổi lịch của hai nhóm thực hành.' },
  { id: 'HS-034', title: 'Danh sách giảng viên hướng dẫn đồ án', category: 'Đồ án tốt nghiệp', submittedBy: 'Đỗ Thị Lan', departmentId: 'mang', submittedAt: '2026-12-04T08:00:00+07:00', durationHours: 7, description: 'Danh sách phân công giảng viên hướng dẫn cho đợt đồ án của bộ môn.' },
];

const academicYears = ['2026-2027', '2025-2026'];
const defaultFilters: DashboardFilters = { academicYear: academicYears[0], semester: '1' };
const updatedAt = '2026-12-04T15:00:00+07:00';

function sum(items: Term[], field: keyof Term): Progress {
  return items.reduce((total, row) => ({ completed: total.completed + row[field][0], target: total.target + row[field][1] }), { completed: 0, target: 0 });
}

function progression(items: Term[], field: 'teaching' | 'research' | 'papers') {
  return items.length ? sum(items, field) : undefined;
}

function rate(items: Term[], field: 'graduation' | 'academicWarning') {
  if (!items.length) return undefined;
  const { completed, target } = sum(items, field);
  return { count: completed, total: target };
}

export function createDashboardPreview(role: Role, approved: Set<string>, assignment?: {
  facultyName: string; department: string | null; portfolio: DashboardScope['portfolio'] | null;
}): { userName: string; gateway: DashboardGateway } {
  const { scope: defaultScope, userName } = roles[role];
  const speciality = assignment?.department ?? (assignment?.portfolio === 'training' ? 'Đào tạo' : assignment?.portfolio === 'research' ? 'Nghiên cứu' : null);
  const scope: DashboardScope = assignment ? {
    ...defaultScope,
    label: speciality ? `${assignment.facultyName} · ${speciality}` : assignment.facultyName,
    portfolio: assignment.portfolio ?? undefined,
  } : defaultScope;
  const permissions = { viewApprovals: role === 'Dean', exportReports: ['Dean', 'ViceDean', 'Secretary'].includes(role) };
  const availableDepartments = scope.kind === 'system' ? [] : ['personal', 'department'].includes(scope.kind) ? departments.slice(0, 1) : departments;
  const jobs = new Map<string, ReportJob>();

  function selectDepartments(filters: DashboardFilters) {
    if (!filters.departmentId) return availableDepartments;
    const selected = availableDepartments.find(department => department.id === filters.departmentId);
    if (!selected) throw new Error('Bộ môn nằm ngoài phạm vi được phép.');
    return [selected];
  }

  function termKeys(filters: DashboardFilters) {
    if (!academicYears.includes(filters.academicYear)) throw new Error('Năm học không có trong dữ liệu mẫu.');
    return (filters.semester === 'all' ? ['1', '2'] : [filters.semester]).map(semester => `${filters.academicYear}:${semester}`);
  }

  function rowsFor(filters: DashboardFilters) {
    const keys = termKeys(filters);
    const selected = selectDepartments(filters);
    if (scope.kind === 'personal') {
      return [{ id: 'personal', name: userName, data: keys.flatMap(key => personalTerms[key] ? [personalTerms[key]] : []) }];
    }
    return selected.map(({ id, shortName }) => ({
      id, name: shortName,
      data: keys.flatMap(key => terms[key] ? [terms[key][departments.findIndex(department => department.id === id)]] : []),
    }));
  }

  function summary(filters: DashboardFilters): DashboardSummary {
    const context = { scope, filters, academicYears, departments: availableDepartments, updatedAt, permissions };
    if (scope.kind === 'system') {
      return { ...context, kind: 'operations', metrics: { apiStatus: 'operational', lastSyncAt: updatedAt, reportJobsPending: 2, reportJobsFailed: 0 } };
    }
    const rows = rowsFor(filters).flatMap(row => row.data);
    const metrics: AcademicMetrics = {
      teachingHours: progression(rows, 'teaching'),
      indexedPublications: scope.portfolio === 'training' ? undefined : progression(rows, 'papers'),
      onTimeGraduation: scope.kind === 'personal' ? undefined : rate(rows, 'graduation'),
      studentWarning: scope.kind === 'personal' ? undefined : rate(rows, 'academicWarning'),
    };
    return { ...context, kind: 'academic', metrics };
  }

  function workload(filters: DashboardFilters): WorkloadRow[] {
    return rowsFor(filters).filter(row => row.data.length).map(({ id, name, data }) => ({
      id, name, teachingHours: sum(data, 'teaching'), researchHours: scope.portfolio === 'training' ? undefined : sum(data, 'research'),
    }));
  }

  function pending(filters: DashboardFilters) {
    if (!permissions.viewApprovals) throw new Error('Vai trò này không có quyền xem hồ sơ chờ duyệt.');
    if (!termKeys(filters).includes('2026-2027:1')) return [];
    const allowed = selectDepartments(filters).map(item => item.id);
    return approvals.filter(item => allowed.includes(item.departmentId) && !approved.has(item.id));
  }

  function warnings(filters: DashboardFilters): EarlyWarning[] {
    if (!termKeys(filters).includes('2026-2027:1')) return [];
    const allowed = selectDepartments(filters).map(item => item.id);
    if (scope.kind === 'system') return [];
    return warningFixtures.filter(item => (
      item.actual > item.limit && allowed.includes(item.departmentId) &&
      (scope.kind !== 'personal' || item.own) &&
      (scope.portfolio !== 'training' || item.kind !== 'labUnavailable') &&
      (item.kind !== 'signatureOverdue' || !approved.has('HS-026'))
    )).map(({ actual, limit, unit, own: _own, ...item }) => ({
      ...item,
      current: numberText(actual) + unit,
      threshold: `> ${numberText(limit)}${unit}`,
    }));
  }

  function report(request: ReportRequest): ReportSheet {
    const { filters } = request;
    const view = summary(filters);
    const department = filters.departmentId ? selectDepartments(filters)[0].name : null;
    const reportRows: ReportSheet['rows'] = [
      ['Chỉ số hoạt động', 'Thực hiện', 'Định mức / tổng số'],
    ];
    if (view.kind === 'academic') {
      const { teachingHours, indexedPublications, onTimeGraduation, studentWarning } = view.metrics;
      if (teachingHours) reportRows.push(['Giờ giảng hoàn thành', teachingHours.completed, teachingHours.target]);
      if (indexedPublications) reportRows.push(['Công bố ISI/Scopus', indexedPublications.completed, indexedPublications.target]);
      if (onTimeGraduation) reportRows.push(['Tốt nghiệp đúng hạn', percentText(onTimeGraduation.count, onTimeGraduation.total), rateText(onTimeGraduation)]);
      if (studentWarning) reportRows.push(['Cảnh báo học vụ', percentText(studentWarning.count, studentWarning.total), rateText(studentWarning)]);
    }
    if (reportRows.length === 1) reportRows.push(['Chưa có số liệu cho kỳ đã chọn.']);
    reportRows.push([], scope.portfolio === 'training' ? ['Bộ môn', 'Giảng dạy (giờ)'] : ['Bộ môn', 'Giảng dạy (giờ)', 'Nghiên cứu (giờ)']);
    for (const row of workload(filters)) {
      const teaching = row.teachingHours ? progressText(row.teachingHours) : null;
      reportRows.push(row.researchHours ? [row.name, teaching, progressText(row.researchHours)] : [row.name, teaching]);
    }
    reportRows.push([], ['Loại cảnh báo', 'Đối tượng', 'Giá trị', 'Ngưỡng', 'Ghi nhận']);
    const alerts = warnings(filters);
    if (!alerts.length) reportRows.push(['Không có cảnh báo trong kỳ đã chọn.']);
    for (const item of alerts) reportRows.push([warningLabels[item.kind], item.subject, item.current, item.threshold, dateTimeText(item.occurredAt)]);
    return {
      title: 'Báo cáo phục vụ kiểm định',
      subtitle: [scope.label, department, semesterLabels[filters.semester], filters.academicYear, `Cập nhật ${dateTimeText(updatedAt)}`, 'Dữ liệu minh họa'].filter(Boolean).join(' · '),
      rows: reportRows,
    };
  }

  return {
    userName,
    gateway: {
      async getSummary(filters, signal) { signal.throwIfAborted(); return summary(filters ?? defaultFilters); },
      async getWorkload(filters, signal) { signal.throwIfAborted(); return workload(filters); },
      async getWarnings(filters, signal) { signal.throwIfAborted(); return warnings(filters); },
      async getApprovals(filters, signal) { signal.throwIfAborted(); return pending(filters); },
      async approvePreview(id) {
        if (!pending(defaultFilters).some(item => item.id === id)) throw new Error('Hồ sơ không còn trong danh sách chờ duyệt.');
        approved.add(id);
      },
      async generateReport(request, signal) {
        signal.throwIfAborted();
        if (!permissions.exportReports) throw new Error('Vai trò này không có quyền xuất báo cáo.');
        const id = crypto.randomUUID();
        const sheet = report(request);
        const { format, filters } = request;
        const artifact = format === 'xlsx'
          ? { kind: 'spreadsheet' as const, sheet, fileName: `bao-cao-kiem-dinh-${filters.academicYear}-${filters.semester}.xlsx` }
          : { kind: 'print' as const, sheet };
        jobs.set(id, { id, format, status: 'ready', artifact });
        return { id, format, status: 'queued' };
      },
      async getReportJob(id, signal) {
        signal.throwIfAborted();
        if (!permissions.exportReports) throw new Error('Vai trò này không có quyền xuất báo cáo.');
        const job = jobs.get(id);
        if (!job) throw new Error('Không tìm thấy yêu cầu tạo báo cáo.');
        return job;
      },
    },
  };
}
