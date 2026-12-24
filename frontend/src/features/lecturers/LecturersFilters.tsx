import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { hasActiveFilters } from '../../shared/list-query';
import { missingValue } from '../../shared/ProfileParts';
import type { Session } from '../../shared/session';
import { academicRankLabels, degreeLabels, lecturersNoun } from './lecturers-api';
import type { DepartmentChoice, FacultyChoice } from './lecturers-api';
import type { LecturerFilterValues, LecturersQuery } from './lecturers-query';

export function LecturersFilters({ session, faculties, departments, query, searchText, total, onSearchTextChange, onChange, onClear }: {
  session: Session;
  faculties: FacultyChoice[];
  departments: DepartmentChoice[];
  query: LecturersQuery;
  searchText: string;
  total: number | undefined;
  onSearchTextChange: (text: string) => void;
  onChange: (changes: Partial<LecturerFilterValues>) => void;
  onClear: () => void;
}) {
  const { role, facultyId } = session.activeAssignment;
  const isAdmin = role === 'Admin';

  return <FilterBar label="Bộ lọc giảng viên" total={total} noun={lecturersNoun} active={hasActiveFilters(query)} onClear={onClear}>
    <SearchFilter label="Tìm giảng viên" value={searchText} onChange={onSearchTextChange} />
    {isAdmin && <FacultyFilter faculties={faculties} value={query.facultyId} onChange={value => onChange({ facultyId: value, departmentId: '' })} />}
    {role !== 'DepartmentHead' && <DepartmentFilter departments={departments} facultyId={isAdmin ? query.facultyId : facultyId}
      value={query.departmentId} onChange={departmentId => onChange({ departmentId })} />}
    <TitleFilter label="Học hàm" allLabel="Tất cả học hàm" titles={academicRankLabels} value={query.academicRank}
      onChange={academicRank => onChange({ academicRank })} />
    <TitleFilter label="Học vị" allLabel="Tất cả học vị" titles={degreeLabels} value={query.degree}
      onChange={degree => onChange({ degree })} />
  </FilterBar>;
}

function TitleFilter<Title extends string>({ label, allLabel, titles, value, onChange }: {
  label: string;
  allLabel: string;
  titles: Record<Title, string>;
  value: '' | Title | 'none';
  onChange: (value: '' | Title | 'none') => void;
}) {
  return <label>{label}
    <select value={value} onChange={event => onChange(event.target.value as '' | Title | 'none')}>
      <option value="">{allLabel}</option>
      {Object.entries<string>(titles).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
      <option value="none">{missingValue}</option>
    </select>
  </label>;
}
