import { describe, expect, test } from 'vitest';
import { emptyAccountFilters, filterAccounts, hasActiveAccountFilters } from './account-filters';
import type { Account, Department } from './account-filters';

const departments: Department[] = [
  { id: 'd-cnpm', facultyId: 'f-khmt', name: 'Công nghệ phần mềm' },
  { id: 'd-httt', facultyId: 'f-khmt', name: 'Hệ thống thông tin' },
  { id: 'd-kt', facultyId: 'f-kt', name: 'Kinh tế số' },
];

const accounts: Account[] = [
  {
    id: 'u-admin',
    name: 'Đặng Nhật Linh',
    email: 'admin@example.test',
    staffCode: 'CB001',
    status: 'ACTIVE',
    departmentId: null,
    assignedElsewhere: false,
    assignments: [
      { id: 'a-1', role: 'Admin', facultyId: null, facultyName: null, departmentId: null, departmentName: null, portfolio: null },
    ],
  },
  {
    id: 'u-mixed',
    name: 'Nguyễn Minh Anh',
    email: 'nmanh@example.test',
    staffCode: 'CB102',
    status: 'ACTIVE',
    departmentId: 'd-cnpm',
    assignedElsewhere: false,
    assignments: [
      { id: 'a-2', role: 'Lecturer', facultyId: 'f-khmt', facultyName: 'Khoa KHMT', departmentId: null, departmentName: null, portfolio: null },
      { id: 'a-3', role: 'Dean', facultyId: 'f-kt', facultyName: 'Khoa Kinh tế', departmentId: null, departmentName: null, portfolio: null },
    ],
  },
  {
    id: 'u-head',
    name: 'Phạm Quang Minh',
    email: null,
    staffCode: 'CB205',
    status: 'ACTIVE',
    departmentId: 'd-httt',
    assignedElsewhere: false,
    assignments: [
      { id: 'a-4', role: 'DepartmentHead', facultyId: 'f-khmt', facultyName: 'Khoa KHMT', departmentId: 'd-cnpm', departmentName: 'Công nghệ phần mềm', portfolio: null },
    ],
  },
  {
    id: 'u-unassigned-dept',
    name: 'Trần Thu Hà',
    email: 'ttha@example.test',
    staffCode: 'CB309',
    status: 'BLOCKED',
    departmentId: 'd-kt',
    assignedElsewhere: false,
    assignments: [],
  },
  {
    id: 'u-unassigned-none',
    name: 'Võ Thị Thanh',
    email: 'vtthanh@example.test',
    staffCode: null,
    status: 'ACTIVE',
    departmentId: null,
    assignedElsewhere: false,
    assignments: [],
  },
];

function ids(list: Account[]) {
  return list.map(account => account.id);
}

describe('account filters', () => {
  test('treats empty and whitespace-only filters as inactive and returns all accounts', () => {
    expect(hasActiveAccountFilters(emptyAccountFilters)).toBe(false);
    expect(hasActiveAccountFilters({ ...emptyAccountFilters, query: '   ' })).toBe(false);
    expect(hasActiveAccountFilters({ ...emptyAccountFilters, query: 'anh' })).toBe(true);
    expect(hasActiveAccountFilters({ ...emptyAccountFilters, facultyId: 'f-khmt' })).toBe(true);
    expect(hasActiveAccountFilters({ ...emptyAccountFilters, departmentId: 'd-cnpm' })).toBe(true);
    expect(hasActiveAccountFilters({ ...emptyAccountFilters, role: 'unassigned' })).toBe(true);

    expect(ids(filterAccounts(accounts, departments, emptyAccountFilters))).toEqual(ids(accounts));
  });

  test('searches by Vietnamese name, email, or staff code case-insensitively', () => {
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, query: 'đặng nhật' }))).toEqual(['u-admin']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, query: 'TTHA@example' }))).toEqual(['u-unassigned-dept']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, query: 'cb205' }))).toEqual(['u-head']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, query: 'khong-ton-tai' }))).toEqual([]);
  });

  test('filters by faculty through an assignment or the person own department', () => {
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, facultyId: 'f-khmt' }))).toEqual(['u-mixed', 'u-head']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, facultyId: 'f-kt' }))).toEqual(['u-mixed', 'u-unassigned-dept']);
  });

  test('filters by department through an assignment or the person own department', () => {
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, departmentId: 'd-cnpm' }))).toEqual(['u-mixed', 'u-head']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, departmentId: 'd-httt' }))).toEqual(['u-head']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, departmentId: 'd-kt' }))).toEqual(['u-unassigned-dept']);
  });

  test('filters by role including global Admin and unassigned accounts', () => {
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, role: 'Admin' }))).toEqual(['u-admin']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, role: 'DepartmentHead' }))).toEqual(['u-head']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, role: 'unassigned' }))).toEqual(['u-unassigned-dept', 'u-unassigned-none']);
  });

  test('requires role and faculty to match on the same assignment', () => {
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, role: 'Dean', facultyId: 'f-khmt' }))).toEqual([]);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, role: 'Dean', facultyId: 'f-kt' }))).toEqual(['u-mixed']);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, role: 'Lecturer', facultyId: 'f-kt' }))).toEqual([]);
    expect(ids(filterAccounts(accounts, departments, { ...emptyAccountFilters, role: 'Lecturer', facultyId: 'f-khmt' }))).toEqual(['u-mixed']);
  });

  test('combines text, faculty, department, and role filters', () => {
    expect(ids(filterAccounts(accounts, departments, {
      query: 'cb102',
      facultyId: 'f-khmt',
      departmentId: 'd-cnpm',
      role: 'Lecturer',
    }))).toEqual(['u-mixed']);

    expect(ids(filterAccounts(accounts, departments, {
      query: 'cb102',
      facultyId: 'f-khmt',
      departmentId: 'd-httt',
      role: 'Lecturer',
    }))).toEqual([]);
  });

  test('combines unassigned role with faculty and department through own department', () => {
    expect(ids(filterAccounts(accounts, departments, {
      query: '',
      facultyId: 'f-kt',
      departmentId: 'd-kt',
      role: 'unassigned',
    }))).toEqual(['u-unassigned-dept']);

    expect(ids(filterAccounts(accounts, departments, {
      query: '',
      facultyId: 'f-khmt',
      departmentId: '',
      role: 'unassigned',
    }))).toEqual([]);
  });
});

test('a person with rights only in another faculty is not listed as having none', () => {
  const elsewhere: Account = {
    id: 'u-elsewhere', name: 'Người ở Khoa khác', email: null, staffCode: 'CB900', status: 'ACTIVE',
    departmentId: 'd-cnpm', assignedElsewhere: true, assignments: [],
  };

  expect(filterAccounts([elsewhere], departments, { ...emptyAccountFilters, role: 'unassigned' })).toEqual([]);
});
