import { hasActiveFilters } from '../../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../../shared/ListFilters';
import { roleLabels, roleOrder } from '../../../shared/roles';
import type { Session } from '../../../shared/session';
import { missingLabel, statusLabels } from './administration-api';
import type { Department, Faculty } from './administration-api';
import type { PeopleFilterValues, PeopleQuery } from './people-query';

export function PeopleFilters({ session, faculties, departments, query, searchText, total, onSearchTextChange, onChange, onClear }: {
  session: Session;
  faculties: Faculty[];
  departments: Department[];
  query: PeopleQuery;
  searchText: string;
  total: number | undefined;
  onSearchTextChange: (text: string) => void;
  onChange: (changes: Partial<PeopleFilterValues>) => void;
  onClear: () => void;
}) {
  const isAdmin = session.activeAssignment.role === 'Admin';

  return <FilterBar label="Bộ lọc người dùng" total={total} noun="người dùng" active={hasActiveFilters(query)} onClear={onClear}>
    <SearchFilter label="Tìm người dùng" value={searchText} onChange={onSearchTextChange} />
    {isAdmin && <FacultyFilter faculties={faculties} value={query.facultyId} onChange={facultyId => onChange({ facultyId, departmentId: '' })} />}
    <DepartmentFilter departments={departments} facultyId={isAdmin ? query.facultyId : session.activeAssignment.facultyId}
      value={query.departmentId} onChange={departmentId => onChange({ departmentId })} />
    <label>Vai trò
      <select value={query.role} onChange={event => onChange({ role: event.target.value as PeopleFilterValues['role'] })}>
        <option value="">Tất cả vai trò</option>
        {roleOrder.map(role => <option value={role} key={role}>{roleLabels[role]}</option>)}
        <option value="unassigned">Chưa có quyền</option>
      </select>
    </label>
    <label>Trạng thái
      <select value={query.status} onChange={event => onChange({ status: event.target.value as PeopleFilterValues['status'] })}>
        <option value="">Tất cả trạng thái</option>
        {Object.entries(statusLabels).map(([status, label]) => <option value={status} key={status}>{label}</option>)}
        <option value="MISSING">{missingLabel}</option>
      </select>
    </label>
  </FilterBar>;
}
