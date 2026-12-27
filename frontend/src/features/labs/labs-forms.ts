import { listProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
import { periods } from '../../shared/timetable';
import type { BookingDetail, EquipmentCondition, EquipmentItem, RoomDetail } from './labs-api';

const maxCodeLength = 50;
const minNameLength = 2;
const maxNameLength = 150;
const minPurposeLength = 2;
const maxPurposeLength = 500;
const minReportTextLength = 2;
const maxReportTextLength = 2000;

function readPositiveInteger(text: string): number | null {
  const trimmed = text.trim();
  if (!/^\d+$/.test(trimmed)) return null;
  const value = Number(trimmed);
  return Number.isSafeInteger(value) && value >= 1 ? value : null;
}

function hasLength(text: string, shortest: number, longest: number): boolean {
  const { length } = text.trim();
  return length >= shortest && length <= longest;
}

export type RoomDraft = {
  facultyId: string;
  code: string;
  name: string;
  capacity: string;
  inUse: boolean;
};

export function emptyRoomDraft(): RoomDraft {
  return { facultyId: '', code: '', name: '', capacity: '', inUse: true };
}

export function roomDraftOf(room: Pick<RoomDetail, 'faculty' | 'code' | 'name' | 'capacity' | 'inUse'>): RoomDraft {
  return {
    facultyId: room.faculty.id,
    code: room.code,
    name: room.name,
    capacity: String(room.capacity),
    inUse: room.inUse,
  };
}

export function checkRoom(draft: RoomDraft, mode: 'create' | 'edit'): Problems<'facultyId' | 'code' | 'name' | 'capacity'> {
  return listProblems({
    facultyId: mode === 'create' && !draft.facultyId && 'Hãy chọn Khoa.',
    code: mode === 'create' && !hasLength(draft.code, 1, maxCodeLength) && `Mã phòng phải từ 1 đến ${maxCodeLength} ký tự.`,
    name: !hasLength(draft.name, minNameLength, maxNameLength) && `Tên phòng phải từ ${minNameLength} đến ${maxNameLength} ký tự.`,
    capacity: readPositiveInteger(draft.capacity) === null && 'Sức chứa phải là số nguyên lớn hơn 0.',
  });
}

export function roomCreateBody(draft: RoomDraft) {
  return {
    facultyId: draft.facultyId,
    code: draft.code.trim(),
    name: draft.name.trim(),
    capacity: Number(draft.capacity.trim()),
    inUse: draft.inUse,
  };
}

export function roomEditBody(draft: RoomDraft, version: string) {
  return {
    name: draft.name.trim(),
    capacity: Number(draft.capacity.trim()),
    inUse: draft.inUse,
    version,
  };
}

export type EquipmentDraft = {
  code: string;
  name: string;
  quantity: string;
  condition: EquipmentCondition;
};

export function emptyEquipmentDraft(): EquipmentDraft {
  return { code: '', name: '', quantity: '1', condition: 'WORKING' };
}

export function equipmentDraftOf(item: Pick<EquipmentItem, 'code' | 'name' | 'quantity' | 'condition'>): EquipmentDraft {
  return {
    code: item.code,
    name: item.name,
    quantity: String(item.quantity),
    condition: item.condition,
  };
}

export function checkEquipment(draft: EquipmentDraft): Problems<'code' | 'name' | 'quantity'> {
  return listProblems({
    code: !hasLength(draft.code, 1, maxCodeLength) && `Mã thiết bị phải từ 1 đến ${maxCodeLength} ký tự.`,
    name: !hasLength(draft.name, minNameLength, maxNameLength) && `Tên thiết bị phải từ ${minNameLength} đến ${maxNameLength} ký tự.`,
    quantity: readPositiveInteger(draft.quantity) === null && 'Số lượng phải là số nguyên lớn hơn 0.',
  });
}

export function equipmentCreateBody(draft: EquipmentDraft) {
  return {
    code: draft.code.trim(),
    name: draft.name.trim(),
    quantity: Number(draft.quantity.trim()),
    condition: draft.condition,
  };
}

export function equipmentEditBody(draft: EquipmentDraft, version: string) {
  return {
    ...equipmentCreateBody(draft),
    version,
  };
}

export type BookingDraft = {
  roomId: string;
  usedOn: string;
  firstPeriod: string;
  lastPeriod: string;
  peopleCount: string;
  purpose: string;
};

export function emptyBookingDraft(today: string, initialRoomId = ''): BookingDraft {
  return {
    roomId: initialRoomId,
    usedOn: today,
    firstPeriod: '',
    lastPeriod: '',
    peopleCount: '',
    purpose: '',
  };
}

export function bookingDraftOf(detail: Pick<BookingDetail, 'room' | 'usedOn' | 'firstPeriod' | 'lastPeriod' | 'peopleCount' | 'purpose'>): BookingDraft {
  return {
    roomId: detail.room.id,
    usedOn: detail.usedOn,
    firstPeriod: String(detail.firstPeriod),
    lastPeriod: String(detail.lastPeriod),
    peopleCount: String(detail.peopleCount),
    purpose: detail.purpose,
  };
}

export function checkBooking(
  draft: BookingDraft, today: string, roomCapacity?: number,
): Problems<'roomId' | 'usedOn' | 'firstPeriod' | 'lastPeriod' | 'peopleCount' | 'purpose'> {
  const firstPeriod = Number(draft.firstPeriod);
  const lastPeriod = Number(draft.lastPeriod);
  const peopleCount = readPositiveInteger(draft.peopleCount);
  const wrongPeriod = 'Tiết học phải từ 1 đến 20.';
  return listProblems({
    roomId: !draft.roomId && 'Hãy chọn phòng Lab.',
    usedOn: !draft.usedOn ? 'Hãy chọn ngày sử dụng.' : draft.usedOn < today && 'Ngày sử dụng phải từ hôm nay trở đi.',
    firstPeriod: !periods.includes(firstPeriod) && wrongPeriod,
    lastPeriod: !periods.includes(lastPeriod) ? wrongPeriod : lastPeriod < firstPeriod && 'Tiết kết thúc không được trước tiết bắt đầu.',
    peopleCount: peopleCount === null ? 'Số người phải là số nguyên lớn hơn 0.'
      : roomCapacity !== undefined && peopleCount > roomCapacity && `Phòng chỉ có ${roomCapacity} chỗ.`,
    purpose: !hasLength(draft.purpose, minPurposeLength, maxPurposeLength) && `Mục đích phải từ ${minPurposeLength} đến ${maxPurposeLength} ký tự.`,
  });
}

export function bookingCreateBody(draft: BookingDraft) {
  return {
    roomId: draft.roomId,
    usedOn: draft.usedOn,
    firstPeriod: Number(draft.firstPeriod),
    lastPeriod: Number(draft.lastPeriod),
    peopleCount: Number(draft.peopleCount.trim()),
    purpose: draft.purpose.trim(),
  };
}

export function bookingEditBody(draft: BookingDraft, version: string) {
  return {
    ...bookingCreateBody(draft),
    version,
  };
}

export function findReportDescriptionProblem(description: string): string {
  const length = description.trim().length;
  return length < minReportTextLength || length > maxReportTextLength
    ? `Mô tả hỏng hóc phải từ ${minReportTextLength} đến ${maxReportTextLength} ký tự.`
    : '';
}

export function checkReportCreate(description: string): Problems<'description'> {
  return listProblems({ description: findReportDescriptionProblem(description) });
}

export function reportCreateBody(equipmentId: string, description: string) {
  return {
    equipmentId,
    description: description.trim(),
  };
}

export function reportStartBody(condition: EquipmentCondition, version: string) {
  return { condition, version };
}

export function findReportOutcomeProblem(outcome: string): string {
  const length = outcome.trim().length;
  return length < minReportTextLength || length > maxReportTextLength
    ? `Kết quả xử lý phải từ ${minReportTextLength} đến ${maxReportTextLength} ký tự.`
    : '';
}

export function checkReportHandle(
  mode: 'start' | 'finish',
  condition: EquipmentCondition | '',
  outcome: string,
): Problems<'condition' | 'outcome'> {
  return listProblems({
    condition: condition === '' && 'Hãy chọn tình trạng thiết bị sau khi xử lý.',
    outcome: mode === 'finish' && findReportOutcomeProblem(outcome),
  });
}

export function reportFinishBody(condition: EquipmentCondition, outcome: string, version: string) {
  return {
    condition,
    outcome: outcome.trim(),
    version,
  };
}
