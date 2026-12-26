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

export function findRoomProblem(draft: RoomDraft, mode: 'create' | 'edit'): string {
  if (mode === 'create') {
    if (!draft.facultyId) return 'Hãy chọn Khoa.';
    const codeLength = draft.code.trim().length;
    if (codeLength < 1 || codeLength > maxCodeLength) return `Mã phòng phải từ 1 đến ${maxCodeLength} ký tự.`;
  }
  const nameLength = draft.name.trim().length;
  if (nameLength < minNameLength || nameLength > maxNameLength) {
    return `Tên phòng phải từ ${minNameLength} đến ${maxNameLength} ký tự.`;
  }
  if (readPositiveInteger(draft.capacity) === null) return 'Sức chứa phải là số nguyên lớn hơn 0.';
  return '';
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

export function findEquipmentProblem(draft: EquipmentDraft): string {
  const codeLength = draft.code.trim().length;
  if (codeLength < 1 || codeLength > maxCodeLength) return `Mã thiết bị phải từ 1 đến ${maxCodeLength} ký tự.`;
  const nameLength = draft.name.trim().length;
  if (nameLength < minNameLength || nameLength > maxNameLength) {
    return `Tên thiết bị phải từ ${minNameLength} đến ${maxNameLength} ký tự.`;
  }
  if (readPositiveInteger(draft.quantity) === null) return 'Số lượng phải là số nguyên lớn hơn 0.';
  return '';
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

export function findBookingProblem(draft: BookingDraft, today: string, roomCapacity?: number): string {
  if (!draft.roomId) return 'Hãy chọn phòng Lab.';
  if (!draft.usedOn) return 'Hãy chọn ngày sử dụng.';
  if (draft.usedOn < today) return 'Ngày sử dụng phải từ hôm nay trở đi.';
  const firstPeriod = Number(draft.firstPeriod);
  const lastPeriod = Number(draft.lastPeriod);
  if (!periods.includes(firstPeriod) || !periods.includes(lastPeriod)) return 'Tiết học phải từ 1 đến 20.';
  if (lastPeriod < firstPeriod) return 'Tiết kết thúc không được trước tiết bắt đầu.';
  const peopleCount = readPositiveInteger(draft.peopleCount);
  if (peopleCount === null) return 'Số người phải là số nguyên lớn hơn 0.';
  if (roomCapacity !== undefined && peopleCount > roomCapacity) return `Phòng chỉ có ${roomCapacity} chỗ.`;
  const purposeLength = draft.purpose.trim().length;
  if (purposeLength < minPurposeLength || purposeLength > maxPurposeLength) {
    return `Mục đích phải từ ${minPurposeLength} đến ${maxPurposeLength} ký tự.`;
  }
  return '';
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

export function reportFinishBody(condition: EquipmentCondition, outcome: string, version: string) {
  return {
    condition,
    outcome: outcome.trim(),
    version,
  };
}
