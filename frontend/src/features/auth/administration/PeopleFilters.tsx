import type { ReactNode } from 'react';
import { Icon } from '../../../shared/Icons';
import { roleLabels, roleOrder } from '../../../shared/roles';
import type { Session } from '../auth-api';
import { statusLabels } from './administration-api';
import type { Department, Faculty } from './administration-api';
import { searchMaxLength } from './people-query';
import type { PeopleFilterValues } from './people-query';

export function PeopleFilters({ session, faculties, departments, filters, searchText, children, onSearchTextChange, onChange }: {
  session: Session;
  faculties: Faculty[];
  departments: Department[];
  filters: PeopleFilterValues;
  searchText: string;
  children: ReactNode;
  onSearchTextChange: (text: string) => void;
  onChange: (changes: Partial<PeopleFilterValues>) => void;
}) {
  const isAdmin = session.activeAssignment.role === 'Admin';
  const facultyId = isAdmin ? filters.facultyId : session.activeAssignment.facultyId;
  const choices = departments.filter(department => department.facultyId === facultyId);
  const allDepartmentsLabel = !facultyId ? 'Chọn Khoa trước' : choices.length === 0 ? 'Khoa này chưa có Bộ môn' : 'Tất cả Bộ môn';

  return <div className="admin-toolbar" role="group" aria-label="Bộ lọc người dùng">
    <div className={`admin-filters${isAdmin ? '' : ' admin-filters-scoped'}`}>
      <label>Tìm người dùng
        <span className="admin-search">
          <Icon name="search" size={17} />
          <input type="search" value={searchText} maxLength={searchMaxLength} onChange={event => onSearchTextChange(event.target.value)} placeholder="Tên, email hoặc mã cán bộ" />
        </span>
      </label>
      {isAdmin && <label>Khoa
        <select value={filters.facultyId} onChange={event => onChange({ facultyId: event.target.value, departmentId: '' })}>
          <option value="">Tất cả Khoa</option>
          {faculties.map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
        </select>
      </label>}
      <label>Bộ môn
        <select value={filters.departmentId} disabled={choices.length === 0} onChange={event => onChange({ departmentId: event.target.value })}>
          <option value="">{allDepartmentsLabel}</option>
          {choices.map(department => <option value={department.id} key={department.id}>{department.name}</option>)}
        </select>
      </label>
      <label>Vai trò
        <select value={filters.role} onChange={event => onChange({ role: event.target.value as PeopleFilterValues['role'] })}>
          <option value="">Tất cả vai trò</option>
          {roleOrder.map(role => <option value={role} key={role}>{roleLabels[role]}</option>)}
          <option value="unassigned">Chưa có quyền</option>
        </select>
      </label>
      <label>Trạng thái
        <select value={filters.status} onChange={event => onChange({ status: event.target.value as PeopleFilterValues['status'] })}>
          <option value="">Tất cả trạng thái</option>
          {Object.entries(statusLabels).map(([status, label]) => <option value={status} key={status}>{label}</option>)}
        </select>
      </label>
    </div>
    <div className="admin-filter-meta">{children}</div>
  </div>;
}
