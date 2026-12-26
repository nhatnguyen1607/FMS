import type { Page } from '../../shared/list-query';
import { requestKindLabels, requestStatusLabels } from '../../shared/request-words';
import type { Portfolio } from '../../shared/session';
import type { BadgeTone } from '../../shared/StatusBadge';
import type { StudentItem } from '../../shared/StudentPicker';

export const requestStatuses = {
  DRAFT: { label: requestStatusLabels.DRAFT, tone: 'neutral' },
  PENDING: { label: requestStatusLabels.PENDING, tone: 'info' },
  APPROVED: { label: requestStatusLabels.APPROVED, tone: 'success' },
  REJECTED: { label: requestStatusLabels.REJECTED, tone: 'danger' },
  WITHDRAWN: { label: requestStatusLabels.WITHDRAWN, tone: 'neutral' },
  CANCELLED: { label: requestStatusLabels.CANCELLED, tone: 'neutral' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const stepResults = {
  APPROVED: { label: 'Đã duyệt', tone: 'success' },
  REJECTED: { label: 'Từ chối', tone: 'danger' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const delegationStates = {
  UPCOMING: { label: 'Sắp tới', tone: 'info' },
  ACTIVE: { label: 'Đang hiệu lực', tone: 'success' },
  ENDED: { label: 'Đã kết thúc', tone: 'neutral' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const timetableNotice = 'Đơn được duyệt không tự đổi thời khóa biểu. Phòng Đào tạo cập nhật thời khóa biểu.';
export const approveAuditNotice = 'FMS lưu tên bạn, thời gian và địa chỉ IP. Đây chưa phải chữ ký số.';
export const deanCannotCreateNotice = 'Trưởng khoa chưa tạo đơn trên FMS được.';
export const noDelegationNotice = 'Trưởng khoa chưa ủy quyền cho bạn duyệt đơn.';
export const noViceDeanNotice = 'Khoa chưa có Phó Trưởng khoa. Admin IT cấp vai trò này.';
export const cancelWaitingLabel = 'Đang xin hủy';
export const delegationCovers = {
  REQUESTS: 'Chỉ duyệt đơn từ',
  ALL: 'Mọi việc của Trưởng khoa',
} as const;
export const overdueLabel = 'Quá 48 giờ';

export type RequestKind = keyof typeof requestKindLabels;
export type RequestStatus = keyof typeof requestStatuses;
export type StepResult = keyof typeof stepResults;
export type DelegationCover = keyof typeof delegationCovers;
export type DelegationState = keyof typeof delegationStates;
export type ApproverRole = 'DepartmentHead' | 'Dean';

export type NamedRef = { id: string; name: string };
export type DepartmentOption = { id: string; name: string; facultyId: string };

export type CurrentStep = {
  stepNo: number;
  role: ApproverRole;
  receivedAt: string;
  overdue: boolean;
  mayDecide: boolean;
};

export type RequestSummary = {
  id: string;
  code: string;
  kind: RequestKind;
  status: RequestStatus;
  title: string;
  author: NamedRef;
  faculty: NamedRef;
  department: NamedRef | null;
  startsOn: string | null;
  endsOn: string | null;
  amount: number | null;
  studentName: string | null;
  createdAt: string;
  current: CurrentStep | null;
  /** Set while the author waits for the faculty to confirm that the approved request is cancelled. */
  cancelRequestedAt: string | null;
};

export type RequestCounts = {
  draft: number;
  pending: number;
  approved: number;
  rejected: number;
  withdrawn: number;
  cancelled: number;
  waiting: number;
  overdue: number;
};

export type ActiveDelegation = { startsOn: string; endsOn: string };

export type RequestPage = Page<RequestSummary> & {
  counts: RequestCounts;
  delegation: ActiveDelegation | null;
};

export type ClassChangeDetail = {
  semesterId: string;
  semesterCode: string;
  classCode: string;
  oldDate: string;
  oldFirstPeriod: number;
  oldLastPeriod: number;
  newDate: string;
  newFirstPeriod: number;
  newLastPeriod: number;
  newRoom: string;
};

/** What the new time meets in the whole school. Certain clashes stop the request, waiting ones only warn. */
export type ClassCheck = { courseName: string | null; certain: string[]; waiting: string[] };

export type RequestStep = {
  stepNo: number;
  role: ApproverRole;
  receivedAt: string | null;
  decidedAt: string | null;
  decidedBy: string | null;
  byDelegation: boolean;
  /** The faculty decided for a department head who left the step waiting for more than 48 hours. */
  inPlace: boolean;
  result: StepResult | null;
  reason: string | null;
  overdue: boolean;
};

export type RequestActions = {
  canEdit: boolean;
  canSubmit: boolean;
  canWithdraw: boolean;
  canDecide: boolean;
  canCopy: boolean;
  canCancel: boolean;
  canSettleCancel: boolean;
};

/** What the days of a leave or travel request meet. It never stops the request. */
export type Absence = {
  startsInPast: boolean;
  others: { id: string; code: string; kind: RequestKind; status: RequestStatus; startsOn: string; endsOn: string }[];
  classes: { classCode: string; courseName: string; day: string; firstPeriod: number; lastPeriod: number; room: string }[];
  classCount: number;
};

export type RequestDetail = RequestSummary & {
  content: string;
  student: StudentItem | null;
  classChange: ClassChangeDetail | null;
  classCheck: ClassCheck | null;
  absence: Absence | null;
  cancelReason: string | null;
  fileName: string | null;
  version: string;
  steps: RequestStep[];
  actions: RequestActions;
};

export type WeeklySessionOption = {
  weekday: number;
  firstPeriod: number;
  lastPeriod: number;
  room: string;
};

export type TaughtClassOption = {
  classCode: string;
  courseName: string;
  sessions: WeeklySessionOption[];
};

export type ClassOptions = {
  startsOn: string;
  endsOn: string;
  classes: TaughtClassOption[];
};

export type ViceDeanCandidate = {
  id: string;
  name: string;
  portfolio: Portfolio | null;
};

export type DelegationItem = {
  id: string;
  viceDean: ViceDeanCandidate;
  startsOn: string;
  endsOn: string;
  delegatedBy: string;
  endedAt: string | null;
  state: DelegationState;
  covers: DelegationCover;
};

export type DelegationsResponse = {
  items: DelegationItem[];
  candidates: ViceDeanCandidate[];
};
