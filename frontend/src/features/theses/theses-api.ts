import type { Page } from '../../shared/list-query';
import type { ReviewStatus } from '../../shared/review-statuses';
import type { BadgeTone } from '../../shared/StatusBadge';

export const thesisStatuses = {
  IN_PROGRESS: { label: 'Đang thực hiện', tone: 'info' },
  PASSED: { label: 'Đạt', tone: 'success' },
  FAILED: { label: 'Không đạt', tone: 'danger' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const councilRoles = { CHAIR: 'Chủ tịch', SECRETARY: 'Thư ký', MEMBER: 'Ủy viên' } as const;

/** The four milestones in their fixed order. */
export const milestoneNames = ['Đề cương', 'Bản thảo', 'Kiểm tra đạo văn', 'Bảo vệ'] as const;

export type ThesisStatus = keyof typeof thesisStatuses;
export type CouncilRole = keyof typeof councilRoles;
export type Person = { id: string; name: string };

export type ThesisSummary = {
  id: string; status: ThesisStatus; studentCode: string; studentName: string; titleVi: string;
  semesterId: string; semesterCode: string; departmentId: string; departmentName: string; facultyId: string; facultyName: string;
  supervisor: Person;
  /** The first milestone that is not completed, or 5 when all are. */
  step: number;
  dueOn: string | null; late: boolean; plagiarismRate: number | null; belowDefenceStandard: boolean;
};

export type ThesisCounts = { steps: number[]; defended: number; late: number; passed: number; failed: number };
export type ThesisPage = Page<ThesisSummary> & { counts: ThesisCounts };

export type Milestone = {
  step: number; dueOn: string; completedAt: string | null; completedBy: string | null; late: boolean; fileName: string | null; note: string | null;
};
export type Scores = { supervisor: number | null; reviewer: number | null; council: number | null; final: number | null };
export type CouncilMember = Person & { role: CouncilRole };
export type ThesisCouncil = { id: string; name: string; status: ReviewStatus; defendsAt: string | null; room: string | null; members: CouncilMember[] };
export type Attempt = { semesterCode: string; titleVi: string; status: ThesisStatus; note: string | null };
export type ThesisActions = Record<'edit' | 'chooseReviewer' | 'approveOutline' | 'submitDraft' | 'checkPlagiarism' | 'enterScores' | 'recordFail' | 'cancel' | 'undoFail', boolean>;
export type ThesisDetail = {
  thesis: ThesisSummary; titleEn: string; version: string; reviewer: Person | null; scores: Scores; milestones: Milestone[];
  council: ThesisCouncil | null; attempts: Attempt[]; can: ThesisActions;
};

export type SemesterDeadlines = { semesterId: string; dates: string[]; version: string | null };
export type ThesisOptions = {
  departments: { id: string; name: string; facultyId: string }[];
  deadlines: SemesterDeadlines[];
};
export type StudentChoice = { id: string; code: string; name: string; failedSemesterCode: string | null };
export type LecturerChoice = Person & { departmentName: string | null; supervising: number };
export type LecturerChoices = { limit: number | null; lecturers: LecturerChoice[] };

export type CouncilSummary = {
  id: string; name: string; status: ReviewStatus; semesterId: string; semesterCode: string; departmentId: string; departmentName: string;
  facultyName: string; defendsAt: string | null; room: string | null; members: number; theses: number;
  submittedAt: string | null; overdue: boolean;
};
export type CouncilThesis = {
  id: string; studentCode: string; studentName: string; titleVi: string; status: ThesisStatus; supervisorId: string; supervisorName: string;
  reviewerName: string | null; hasScores: boolean;
};
export type CouncilDetail = {
  council: CouncilSummary; version: string; reviewerName: string | null; reviewedAt: string | null; reviewNote: string | null;
  members: CouncilMember[]; theses: CouncilThesis[]; can: { edit: boolean; review: boolean; reopen: boolean };
};

const notDefended = milestoneNames.length;

/** Where a thesis stands, in the words of the list. */
export function describeProgress({ status, step }: Pick<ThesisSummary, 'status' | 'step'>): string {
  if (step > notDefended) return status === 'IN_PROGRESS' ? 'Đã có điểm bảo vệ' : `${thesisStatuses[status].label} sau bảo vệ`;
  const milestone = milestoneNames[step - 1];
  return status === 'FAILED' ? `Dừng ở mốc ${milestone}` : milestone;
}

/** Why the council cannot be sent to the Dean yet, or null when it can. */
export function describeCouncilObstacle({ council, members, theses }: Pick<CouncilDetail, 'council' | 'members' | 'theses'>): string | null {
  if (theses.length === 0) return 'Cần xếp ít nhất một khóa luận trước khi gửi.';
  if (council.defendsAt === null || council.room === null) return 'Cần đặt thời gian và phòng bảo vệ.';
  if (!members.some(({ role }) => role === 'CHAIR')) return 'Cần chọn chủ tịch hội đồng.';
  const secretary = members.find(({ role }) => role === 'SECRETARY');
  if (!secretary) return 'Cần chọn thư ký, người sẽ nhập điểm sau buổi bảo vệ.';
  const supervised = theses.filter(({ supervisorId }) => supervisorId === secretary.id);
  if (supervised.length > 0) return `Thư ký ${secretary.name} đang hướng dẫn ${supervised.map(({ studentName }) => studentName).join(', ')}. Hãy chọn thư ký khác vì thư ký là người nhập điểm.`;
  const withoutReviewer = theses.filter(({ reviewerName }) => reviewerName === null);
  return withoutReviewer.length === 0 ? null
    : `Chưa có giảng viên phản biện: ${withoutReviewer.map(({ studentName }) => studentName).join(', ')}.`;
}
