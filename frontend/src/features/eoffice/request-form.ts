import { listProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
import { formatNumber } from '../../shared/format-number';
import { findPdfProblem } from '../../shared/pdf-file';
import type { StudentItem } from '../../shared/StudentPicker';
import { isSameRoom, periods, shiftDay, weekdayOf } from '../../shared/timetable';
import type {
  ApproverRole,
  RequestDetail,
  RequestKind,
  WeeklySessionOption,
} from './eoffice-api';

const maxAmount = 999_999_999_999;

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

/** The days of the semester that fall on the weekday of a session. */
export function datesForSession(startsOn: string, endsOn: string, weekday: number): string[] {
  const dates: string[] = [];
  const offset = (weekday - weekdayOf(startsOn) + 7) % 7;
  for (let text = shiftDay(startsOn, offset); text <= endsOn; text = shiftDay(text, 7)) {
    dates.push(text);
  }
  return dates;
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

type ClassChangeField = 'semesterId' | 'classCode' | 'sessionKey' | 'oldDate' | 'newDate' | 'newFirstPeriod' | 'newLastPeriod' | 'newRoom';
export type RequestProblems = Problems<ClassChangeField | 'kind' | 'title' | 'content' | 'startsOn' | 'endsOn' | 'amount' | 'student' | 'file'>;

function checkOldDate(day: string, classContext: ClassChangeContext): string {
  if (!day) return 'Hãy chọn ngày học cũ.';
  if (!classContext?.session) return '';
  const isInTimetable = day >= classContext.startsOn && day <= classContext.endsOn && weekdayOf(day) === classContext.session.weekday;
  return isInTimetable ? '' : 'Ngày học cũ không khớp với thời khóa biểu của lớp.';
}

function checkNewDate(day: string, classContext: ClassChangeContext): string {
  if (!day) return 'Hãy chọn ngày học mới.';
  return classContext && (day < classContext.startsOn || day > classContext.endsOn) ? 'Ngày học mới phải nằm trong học kỳ.' : '';
}

function checkClassChange(draft: RequestDraft, classContext: ClassChangeContext): Problems<ClassChangeField> {
  const first = Number(draft.newFirstPeriod);
  const last = Number(draft.newLastPeriod);
  const room = draft.newRoom.trim();
  const wrongPeriod = 'Tiết học phải từ 1 đến 20.';
  const problems = listProblems<ClassChangeField>({
    semesterId: !draft.semesterId && 'Hãy chọn học kỳ.',
    classCode: !draft.classCode && 'Hãy chọn một lớp bạn đang dạy.',
    sessionKey: !draft.sessionKey && 'Hãy chọn buổi học cần đổi.',
    oldDate: checkOldDate(draft.oldDate, classContext),
    newDate: checkNewDate(draft.newDate, classContext),
    newFirstPeriod: !periods.includes(first) && wrongPeriod,
    newLastPeriod: !periods.includes(last) ? wrongPeriod : last < first && 'Tiết kết thúc không được trước tiết bắt đầu.',
    newRoom: (room.length < 1 || room.length > maxRoomLength) && `Phòng học mới phải từ 1 đến ${maxRoomLength} ký tự.`,
  });
  const session = classContext?.session;
  const isUnchanged = session && draft.newDate === draft.oldDate && first === session.firstPeriod && last === session.lastPeriod && isSameRoom(room, session.room);
  return isUnchanged && Object.keys(problems).length === 0 ? { newDate: 'Lịch mới phải khác lịch cũ.' } : problems;
}

function checkPeriod({ startsOn, endsOn }: RequestDraft): Problems<'startsOn' | 'endsOn'> {
  return listProblems({
    startsOn: !startsOn && 'Hãy chọn ngày bắt đầu.',
    endsOn: !endsOn ? 'Hãy chọn ngày kết thúc.' : endsOn < startsOn && 'Ngày kết thúc không được trước ngày bắt đầu.',
  });
}

/** An internship may leave out its dates, but not one of them. */
function checkInternship(draft: RequestDraft): Problems<'startsOn' | 'endsOn'> {
  const { startsOn, endsOn } = draft;
  if (!startsOn && !endsOn) return {};
  const oneMissing = 'Hãy nhập cả ngày bắt đầu và ngày kết thúc thực tập, hoặc để trống cả hai.';
  return startsOn && endsOn ? checkPeriod(draft) : listProblems({ startsOn: !startsOn && oneMissing, endsOn: !endsOn && oneMissing });
}

export function checkRequest(draft: RequestDraft, file: File | null, classContext: ClassChangeContext = null): RequestProblems {
  if (!draft.kind) return { kind: 'Hãy chọn loại đơn.' };
  const titleLength = draft.title.trim().length;
  const contentLength = draft.content.trim().length;
  return {
    ...(draft.kind === 'LEAVE' || draft.kind === 'TRAVEL') && checkPeriod(draft),
    ...draft.kind === 'REFERRAL' && checkInternship(draft),
    ...draft.kind === 'CLASS_CHANGE' && checkClassChange(draft, classContext),
    ...listProblems({
      amount: draft.kind === 'PURCHASE' && (draft.amount === '' || Number(draft.amount) > maxAmount)
        && 'Số tiền phải là số nguyên đồng từ 1 đến 999.999.999.999.',
      student: draft.kind === 'REFERRAL' && !draft.student && 'Hãy chọn sinh viên.',
      title: (titleLength < minTitleLength || titleLength > maxTitleLength) && `Tiêu đề phải từ ${minTitleLength} đến ${maxTitleLength} ký tự.`,
      content: (contentLength < minContentLength || contentLength > maxContentLength) && `Nội dung phải từ ${minContentLength} đến ${maxContentLength} ký tự.`,
      file: file !== null && findPdfProblem(file),
    }),
  };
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
