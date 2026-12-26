import { formatNumber } from '../../shared/format-number';
import { findPdfProblem } from '../../shared/pdf-file';
import type { StudentItem } from '../../shared/StudentPicker';
import type {
  ApproverRole,
  RequestDetail,
  RequestKind,
  WeeklySessionOption,
} from './eoffice-api';

const maxAmount = 999_999_999_999;
export const periods = Array.from({ length: 20 }, (_, index) => index + 1);

const minTitleLength = 2;
const maxTitleLength = 200;
const minContentLength = 2;
const maxContentLength = 5000;
const maxRoomLength = 50;

export type RequestDraft = {
  kind: '' | RequestKind;
  title: string;
  content: string;
  startsOn: string;
  endsOn: string;
  amount: string;
  student: StudentItem | null;
  semesterId: string;
  classCode: string;
  sessionKey: string;
  oldDate: string;
  newDate: string;
  newFirstPeriod: string;
  newLastPeriod: string;
  newRoom: string;
};

export type ClassChangeContext = {
  startsOn: string;
  endsOn: string;
  session: WeeklySessionOption | null;
} | null;

export function sessionKeyOf(session: Pick<WeeklySessionOption, 'weekday' | 'firstPeriod'>): string {
  return `${session.weekday}:${session.firstPeriod}`;
}

const utcDay = (day: string): Date => new Date(`${day}T00:00:00Z`);

/** Monday is 1 and Sunday is 7, as in the timetable. */
export function weekdayOf(day: string): number {
  return utcDay(day).getUTCDay() || 7;
}

/** The days of the semester that fall on the weekday of a session. */
export function datesForSession(startsOn: string, endsOn: string, weekday: number): string[] {
  const dates: string[] = [];
  const day = utcDay(startsOn);
  day.setUTCDate(day.getUTCDate() + (weekday - weekdayOf(startsOn) + 7) % 7);
  for (let text = isoDay(day); text <= endsOn; text = isoDay(day)) {
    dates.push(text);
    day.setUTCDate(day.getUTCDate() + 7);
  }
  return dates;
}

function isoDay(day: Date): string {
  return day.toISOString().slice(0, 10);
}

/** The draft keeps the digits only, without leading zeros. */
export function readAmountDigits(typed: string): string {
  return typed.replace(/\D/g, '').replace(/^0+/, '');
}

export function formatAmountDigits(digits: string): string {
  return digits === '' ? '' : formatNumber(Number(digits));
}

export function approverRolesFor(kind: RequestKind, isDepartmentHead: boolean): readonly ApproverRole[] {
  if (kind === 'REFERRAL') return ['Dean'];
  return isDepartmentHead ? ['Dean'] : ['DepartmentHead', 'Dean'];
}

export function emptyRequestDraft(fixedKind?: RequestKind): RequestDraft {
  return {
    kind: fixedKind ?? '',
    title: '',
    content: '',
    startsOn: '',
    endsOn: '',
    amount: '',
    student: null,
    semesterId: '',
    classCode: '',
    sessionKey: '',
    oldDate: '',
    newDate: '',
    newFirstPeriod: '',
    newLastPeriod: '',
    newRoom: '',
  };
}

export function requestDraftOf(detail: RequestDetail): RequestDraft {
  const change = detail.classChange;
  return {
    kind: detail.kind,
    title: detail.title,
    content: detail.content,
    startsOn: detail.startsOn ?? '',
    endsOn: detail.endsOn ?? '',
    amount: detail.amount === null ? '' : String(detail.amount),
    student: detail.student,
    semesterId: change?.semesterId ?? '',
    classCode: change?.classCode ?? '',
    sessionKey: change ? sessionKeyOf({ weekday: weekdayOf(change.oldDate), firstPeriod: change.oldFirstPeriod }) : '',
    oldDate: change?.oldDate ?? '',
    newDate: change?.newDate ?? '',
    newFirstPeriod: change ? String(change.newFirstPeriod) : '',
    newLastPeriod: change ? String(change.newLastPeriod) : '',
    newRoom: change?.newRoom ?? '',
  };
}

function findClassChangeProblem(draft: RequestDraft, classContext: ClassChangeContext): string {
  if (!draft.semesterId) return 'Hãy chọn học kỳ.';
  if (!draft.classCode) return 'Hãy chọn một lớp bạn đang dạy.';
  if (!draft.sessionKey) return 'Hãy chọn buổi học cần đổi.';
  if (!draft.oldDate) return 'Hãy chọn ngày học cũ.';
  if (classContext?.session) {
    if (draft.oldDate < classContext.startsOn || draft.oldDate > classContext.endsOn) {
      return 'Ngày học cũ không khớp với thời khóa biểu của lớp.';
    }
    if (weekdayOf(draft.oldDate) !== classContext.session.weekday) {
      return 'Ngày học cũ không khớp với thời khóa biểu của lớp.';
    }
  }
  if (!draft.newDate) return 'Hãy chọn ngày học mới.';
  if (classContext && (draft.newDate < classContext.startsOn || draft.newDate > classContext.endsOn)) {
    return 'Ngày học mới phải nằm trong học kỳ.';
  }
  const newFirst = Number(draft.newFirstPeriod);
  const newLast = Number(draft.newLastPeriod);
  if (!periods.includes(newFirst) || !periods.includes(newLast)) return 'Tiết học phải từ 1 đến 20.';
  if (newLast < newFirst) return 'Tiết kết thúc không được trước tiết bắt đầu.';
  const room = draft.newRoom.trim();
  if (room.length < 1 || room.length > maxRoomLength) return `Phòng học mới phải từ 1 đến ${maxRoomLength} ký tự.`;
  if (
    classContext?.session
    && draft.newDate === draft.oldDate
    && newFirst === classContext.session.firstPeriod
    && newLast === classContext.session.lastPeriod
    && room === classContext.session.room
  ) {
    return 'Lịch mới phải khác lịch cũ.';
  }
  return '';
}

export function findRequestProblem(
  draft: RequestDraft,
  file: File | null,
  classContext: ClassChangeContext = null,
): string {
  if (!draft.kind) return 'Hãy chọn loại đơn.';
  const titleLength = draft.title.trim().length;
  if (titleLength < minTitleLength || titleLength > maxTitleLength) {
    return `Tiêu đề phải từ ${minTitleLength} đến ${maxTitleLength} ký tự.`;
  }
  const contentLength = draft.content.trim().length;
  if (contentLength < minContentLength || contentLength > maxContentLength) {
    return `Nội dung phải từ ${minContentLength} đến ${maxContentLength} ký tự.`;
  }
  if (draft.kind === 'LEAVE' || draft.kind === 'TRAVEL') {
    if (!draft.startsOn || !draft.endsOn) return 'Hãy chọn ngày bắt đầu và ngày kết thúc.';
    if (draft.endsOn < draft.startsOn) return 'Ngày kết thúc không được trước ngày bắt đầu.';
  } else if (draft.kind === 'PURCHASE') {
    if (draft.amount === '' || Number(draft.amount) > maxAmount) return 'Số tiền phải là số nguyên đồng từ 1 đến 999.999.999.999.';
  } else if (draft.kind === 'REFERRAL') {
    if (!draft.student) return 'Hãy chọn sinh viên.';
    const hasStart = draft.startsOn !== '';
    const hasEnd = draft.endsOn !== '';
    if (hasStart !== hasEnd) return 'Hãy nhập cả ngày bắt đầu và ngày kết thúc thực tập, hoặc để trống cả hai.';
    if (hasStart && draft.endsOn < draft.startsOn) return 'Ngày kết thúc không được trước ngày bắt đầu.';
  } else if (draft.kind === 'CLASS_CHANGE') {
    const classProblem = findClassChangeProblem(draft, classContext);
    if (classProblem) return classProblem;
  }
  return file ? findPdfProblem(file) : '';
}

export function requestFormBody(
  draft: RequestDraft,
  options: {
    mode: 'create' | 'edit';
    submit?: boolean;
    file: File | null;
    removeFile?: boolean;
    version?: string;
  },
): FormData {
  const form = new FormData();
  if (options.mode === 'create' && draft.kind) form.append('kind', draft.kind);
  form.append('title', draft.title.trim());
  form.append('content', draft.content.trim());
  if (draft.kind === 'LEAVE' || draft.kind === 'TRAVEL') {
    form.append('startsOn', draft.startsOn);
    form.append('endsOn', draft.endsOn);
  } else if (draft.kind === 'REFERRAL') {
    if (draft.student) form.append('studentId', draft.student.id);
    if (draft.startsOn && draft.endsOn) {
      form.append('startsOn', draft.startsOn);
      form.append('endsOn', draft.endsOn);
    }
  } else if (draft.kind === 'PURCHASE') {
    form.append('amount', draft.amount);
  } else if (draft.kind === 'CLASS_CHANGE') {
    form.append('semesterId', draft.semesterId);
    form.append('classCode', draft.classCode);
    form.append('oldDate', draft.oldDate);
    form.append('oldFirstPeriod', draft.sessionKey.split(':')[1]);
    form.append('newDate', draft.newDate);
    form.append('newFirstPeriod', draft.newFirstPeriod);
    form.append('newLastPeriod', draft.newLastPeriod);
    form.append('newRoom', draft.newRoom.trim());
  }
  if (options.submit) form.append('submit', 'true');
  if (options.mode === 'edit') {
    if (options.version) form.append('version', options.version);
    if (options.removeFile && !options.file) form.append('removeFile', 'true');
  }
  if (options.file) form.append('file', options.file);
  return form;
}
