import { describe, expect, test } from 'vitest';
import type { Problems } from '../../shared/form-problems';
import { mondayOf, shiftDay, weekDays, weekdayOf } from '../../shared/timetable';
import {
  canApproveBookings,
  canBookLabs,
  canFilterBookingsByDepartment,
  canHandleReports,
  canManageRooms,
  canSeeRoomUse,
  canSeeLabs,
} from './labs-access';
import { labsAddress, readLabsAddress } from './labs-address';
import { describeEquipmentSummary } from './labs-api';
import {
  bookingCreateBody,
  bookingDraftOf,
  bookingEditBody,
  emptyBookingDraft,
  emptyEquipmentDraft,
  emptyRoomDraft,
  equipmentCreateBody,
  equipmentDraftOf,
  equipmentEditBody,
  checkBooking,
  checkEquipment,
  checkReportCreate,
  checkReportHandle,
  findReportDescriptionProblem,
  findReportOutcomeProblem,
  checkRoom,
  reportCreateBody,
  reportFinishBody,
  reportStartBody,
  roomCreateBody,
  roomDraftOf,
  roomEditBody,
} from './labs-forms';
import {
  bookingsPath,
  emptyBookingsQuery,
  emptyReportsQuery,
  emptyRoomsQuery,
  isInvalidDateRange,
  reportsPath,
  roomOptionsListPath,
  roomsPath,
  toggleBookingGroup,
  toggleRoomGroup,
} from './labs-query';

const firstOf = (problems: Problems): string => Object.values(problems)[0] ?? '';

const sampleId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e01';
const facultyId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e10';

describe('labs access and addresses', () => {
  test('checks role and portfolio permissions', () => {
    const facilities = { role: 'ViceDean', portfolio: 'facilities' } as const;
    const training = { role: 'ViceDean', portfolio: 'training' } as const;
    const research = { role: 'ViceDean', portfolio: 'research' } as const;
    const admin = { role: 'Admin', portfolio: null } as const;
    const dean = { role: 'Dean', portfolio: null } as const;
    const head = { role: 'DepartmentHead', portfolio: null } as const;
    const secretary = { role: 'Secretary', portfolio: null } as const;
    const lecturer = { role: 'Lecturer', portfolio: null } as const;

    expect([admin, dean, facilities, head, secretary, lecturer].every(canSeeLabs)).toBe(true);
    expect([training, research, { role: 'ViceDean', portfolio: null } as const].some(canSeeLabs)).toBe(false);

    expect(canManageRooms(admin)).toBe(true);
    expect(canManageRooms(secretary)).toBe(false);

    expect([lecturer, head, secretary].every(canBookLabs)).toBe(true);
    expect([dean, facilities, admin].some(canBookLabs)).toBe(false);

    expect([secretary, facilities].every(canApproveBookings)).toBe(true);
    expect([dean, head, lecturer, admin, training].some(canApproveBookings)).toBe(false);

    expect([lecturer, head, secretary, facilities, dean].every(canSeeRoomUse)).toBe(true);
    expect([admin, training].some(canSeeRoomUse)).toBe(false);

    expect(canHandleReports(secretary)).toBe(true);
    expect([admin, dean, facilities, head, lecturer].some(canHandleReports)).toBe(false);

    expect([dean, secretary, facilities].every(canFilterBookingsByDepartment)).toBe(true);
    expect([admin, head, lecturer, training].some(canFilterBookingsByDepartment)).toBe(false);
  });

  test('reads and builds lab addresses', () => {
    expect(readLabsAddress('/labs')).toEqual({ area: 'labs', id: null });
    expect(readLabsAddress('/labs/')).toEqual({ area: 'labs', id: null });
    expect(readLabsAddress(`/labs/${sampleId}`)).toEqual({ area: 'labs', id: sampleId });
    expect(readLabsAddress('/labs/invalid')).toEqual({ area: 'labs', id: null });
    expect(readLabsAddress('/lab-bookings')).toEqual({ area: 'lab-bookings', id: null });
    expect(readLabsAddress(`/lab-bookings/${sampleId}`)).toEqual({ area: 'lab-bookings', id: sampleId });
    expect(readLabsAddress('/lab-bookings/invalid')).toEqual({ area: 'lab-bookings', id: null });
    expect(readLabsAddress('/equipment-reports')).toEqual({ area: 'equipment-reports', id: null });
    expect(readLabsAddress('/equipment-reports/')).toEqual({ area: 'equipment-reports', id: null });
    expect(readLabsAddress('/other')).toBeNull();

    expect(labsAddress({ area: 'labs', id: null })).toBe('/labs');
    expect(labsAddress({ area: 'labs', id: sampleId })).toBe(`/labs/${sampleId}`);
    expect(labsAddress({ area: 'lab-bookings', id: null })).toBe('/lab-bookings');
    expect(labsAddress({ area: 'lab-bookings', id: sampleId })).toBe(`/lab-bookings/${sampleId}`);
    expect(labsAddress({ area: 'equipment-reports', id: null })).toBe('/equipment-reports');
    expect(reportsPath(emptyReportsQuery, 'one-report')).toBe('/labs/reports?id=one-report');
  });
});

describe('labs queries and helpers', () => {
  test('builds room, booking and report list paths', () => {
    expect(roomsPath(emptyRoomsQuery)).toBe('/labs/rooms?page=1&pageSize=20');
    expect(roomsPath({ ...emptyRoomsQuery, inUse: 'true', search: 'A101' }))
      .toBe('/labs/rooms?search=A101&inUse=true&page=1&pageSize=20');
    expect(toggleRoomGroup(emptyRoomsQuery, { broken: 'true' })).toEqual({ inUse: '', broken: 'true' });
    expect(toggleRoomGroup({ ...emptyRoomsQuery, broken: 'true' }, { broken: 'true' })).toEqual({ inUse: '', broken: '' });
    expect(roomOptionsListPath).toBe('/labs/rooms?page=1&pageSize=100');

    expect(bookingsPath(emptyBookingsQuery)).toBe('/labs/bookings?page=1&pageSize=20');
    expect(bookingsPath({ ...emptyBookingsQuery, waiting: 'true', from: '2026-12-01', to: '2026-12-31' }))
      .toBe('/labs/bookings?from=2026-12-01&to=2026-12-31&waiting=true&page=1&pageSize=20');
    expect(isInvalidDateRange({ from: '2026-12-31', to: '2026-12-01' })).toBe(true);
    expect(bookingsPath({ ...emptyBookingsQuery, from: '2026-12-31', to: '2026-12-01' })).toBeNull();
    expect(toggleBookingGroup(emptyBookingsQuery, { status: 'APPROVED' })).toEqual({ status: 'APPROVED', waiting: '' });
    expect(toggleBookingGroup({ ...emptyBookingsQuery, status: 'APPROVED' }, { status: 'APPROVED' }))
      .toEqual({ status: '', waiting: '' });

    expect(reportsPath(emptyReportsQuery)).toBe('/labs/reports?page=1&pageSize=20');
    expect(reportsPath({ ...emptyReportsQuery, status: 'NEW' })).toBe('/labs/reports?status=NEW&page=1&pageSize=20');
    expect(reportsPath({ ...emptyReportsQuery, status: 'OPEN' })).toBe('/labs/reports?status=OPEN&page=1&pageSize=20');
  });

  test('describes equipment counts in words', () => {
    expect(describeEquipmentSummary(0, 0)).toBe('Chưa có');
    expect(describeEquipmentSummary(12, 0)).toBe('12 thiết bị');
    expect(describeEquipmentSummary(12, 2)).toBe('12 thiết bị (2 đang hỏng hoặc được báo hỏng)');
  });

  test('computes week dates across Sunday and year boundaries', () => {
    expect(weekdayOf('2026-12-27')).toBe(7);
    expect(mondayOf('2026-12-26')).toBe('2026-12-21');
    expect(mondayOf('2026-12-27')).toBe('2026-12-21');
    expect(mondayOf('2027-01-01')).toBe('2026-12-28');
    expect(shiftDay('2026-12-28', 7)).toBe('2027-01-04');
    expect(weekDays('2026-12-28')).toEqual([
      '2026-12-28',
      '2026-12-29',
      '2026-12-30',
      '2026-12-31',
      '2027-01-01',
      '2027-01-02',
      '2027-01-03',
    ]);
  });
});

describe('labs forms and payloads', () => {
  test('validates and builds room payloads', () => {
    expect(firstOf(checkRoom(emptyRoomDraft(), 'create'))).toContain('Khoa');
    const room = { facultyId, code: ' A101 ', name: ' Phòng thực hành AI ', capacity: '40', inUse: true };
    expect(firstOf(checkRoom(room, 'create'))).toBe('');
    expect(firstOf(checkRoom({ ...room, capacity: '0' }, 'edit'))).toContain('Sức chứa');
    expect(roomCreateBody(room)).toEqual({
      facultyId,
      code: 'A101',
      name: 'Phòng thực hành AI',
      capacity: 40,
      inUse: true,
    });
    expect(roomEditBody(room, 'v1')).toEqual({
      name: 'Phòng thực hành AI',
      capacity: 40,
      inUse: true,
      version: 'v1',
    });
    expect(roomDraftOf({ faculty: { id: facultyId, name: 'KHMT' }, code: 'A101', name: 'Lab AI', capacity: 40, inUse: false }))
      .toEqual({ facultyId, code: 'A101', name: 'Lab AI', capacity: '40', inUse: false });
  });

  test('validates and builds equipment payloads', () => {
    expect(firstOf(checkEquipment(emptyEquipmentDraft()))).toContain('Mã thiết bị');
    const item = { code: ' PC-01 ', name: ' Máy tính để bàn ', quantity: '30', condition: 'WORKING' as const };
    expect(firstOf(checkEquipment(item))).toBe('');
    expect(firstOf(checkEquipment({ ...item, quantity: '1.5' }))).toContain('Số lượng');
    expect(equipmentCreateBody(item)).toEqual({
      code: 'PC-01',
      name: 'Máy tính để bàn',
      quantity: 30,
      condition: 'WORKING',
    });
    expect(equipmentEditBody({ ...item, condition: 'BROKEN' }, 'v2')).toEqual({
      code: 'PC-01',
      name: 'Máy tính để bàn',
      quantity: 30,
      condition: 'BROKEN',
      version: 'v2',
    });
    expect(equipmentDraftOf({ code: 'PC-01', name: 'Máy tính', quantity: 30, condition: 'BROKEN' }))
      .toEqual({ code: 'PC-01', name: 'Máy tính', quantity: '30', condition: 'BROKEN' });
  });

  test('validates and builds booking payloads including capacity and date rules', () => {
    const today = '2026-12-26';
    expect(firstOf(checkBooking(emptyBookingDraft(today), today))).toContain('phòng Lab');
    const draft = {
      roomId: sampleId,
      usedOn: '2026-12-28',
      firstPeriod: '1',
      lastPeriod: '3',
      peopleCount: '25',
      purpose: ' Thực hành cấu trúc dữ liệu ',
    };
    expect(firstOf(checkBooking(draft, today, 30))).toBe('');
    expect(firstOf(checkBooking({ ...draft, usedOn: '2026-12-25' }, today, 30)))
      .toBe('Ngày sử dụng phải từ hôm nay trở đi.');
    expect(firstOf(checkBooking({ ...draft, lastPeriod: '1', firstPeriod: '3' }, today, 30)))
      .toContain('Tiết kết thúc');
    expect(firstOf(checkBooking({ ...draft, peopleCount: '31' }, today, 30)))
      .toBe('Phòng chỉ có 30 chỗ.');

    expect(bookingCreateBody(draft)).toEqual({
      roomId: sampleId,
      usedOn: '2026-12-28',
      firstPeriod: 1,
      lastPeriod: 3,
      peopleCount: 25,
      purpose: 'Thực hành cấu trúc dữ liệu',
    });
    expect(bookingEditBody(draft, 'v3')).toEqual({
      roomId: sampleId,
      usedOn: '2026-12-28',
      firstPeriod: 1,
      lastPeriod: 3,
      peopleCount: 25,
      purpose: 'Thực hành cấu trúc dữ liệu',
      version: 'v3',
    });
    expect(bookingDraftOf({
      room: { id: sampleId, code: 'A101', name: 'Lab AI' },
      usedOn: '2026-12-28',
      firstPeriod: 2,
      lastPeriod: 4,
      peopleCount: 20,
      purpose: 'Hội thảo',
    })).toEqual({
      roomId: sampleId,
      usedOn: '2026-12-28',
      firstPeriod: '2',
      lastPeriod: '4',
      peopleCount: '20',
      purpose: 'Hội thảo',
    });
  });

  test('validates and builds report payloads', () => {
    expect(findReportDescriptionProblem('x')).toContain('Mô tả hỏng hóc');
    expect(findReportDescriptionProblem('Màn hình không lên')).toBe('');
    expect(checkReportCreate('x').description).toContain('Mô tả hỏng hóc');
    expect(checkReportCreate('Màn hình không lên')).toEqual({});
    expect(reportCreateBody(sampleId, ' Màn hình không lên ')).toEqual({
      equipmentId: sampleId,
      description: 'Màn hình không lên',
    });
    expect(reportStartBody('BROKEN', 'v1')).toEqual({ condition: 'BROKEN', version: 'v1' });
    expect(findReportOutcomeProblem(' ')).toContain('Kết quả xử lý');
    expect(findReportOutcomeProblem('Đã thay nguồn mới')).toBe('');
    expect(checkReportHandle('start', '', '')).toEqual({ condition: 'Hãy chọn tình trạng thiết bị sau khi xử lý.' });
    expect(checkReportHandle('start', 'BROKEN', '')).toEqual({});
    expect(checkReportHandle('finish', '', ' ')).toEqual({
      condition: 'Hãy chọn tình trạng thiết bị sau khi xử lý.',
      outcome: 'Kết quả xử lý phải từ 2 đến 2000 ký tự.',
    });
    expect(checkReportHandle('finish', 'WORKING', 'Đã thay nguồn mới')).toEqual({});
    expect(reportFinishBody('WORKING', ' Đã thay nguồn mới ', 'v2')).toEqual({
      condition: 'WORKING',
      outcome: 'Đã thay nguồn mới',
      version: 'v2',
    });
  });
});
