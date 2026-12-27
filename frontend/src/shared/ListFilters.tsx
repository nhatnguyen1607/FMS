import { Children, useId, useState } from 'react';
import type { ReactNode } from 'react';
import { FieldProblem, isWrong } from './form-problems';
import { formatNumber } from './format-number';
import { Icon } from './Icons';
import { searchMaxLength } from './list-query';

type Choice = { id: string; name: string };

/** On a phone only the first filter shows until the person opens the rest, so the list starts on the first screen. */
export function FilterBar({ label, total, noun, active, onClear, children }: {
  label: string;
  total: number | undefined;
  noun: string;
  active: boolean;
  onClear: () => void;
  children: ReactNode;
}) {
  const [open, setOpen] = useState(false);
  const filtersId = useId();
  return <div className="workspace-toolbar" role="group" aria-label={label}>
    <div className={`workspace-filters${open ? ' is-open' : ''}`} id={filtersId}>{children}</div>
    <div className="workspace-filter-meta">
      {Children.toArray(children).length > 1 && <button className="workspace-button workspace-filter-toggle" type="button" aria-expanded={open} aria-controls={filtersId}
        onClick={() => setOpen(!open)}>{open ? 'Thu gọn bộ lọc' : active ? 'Bộ lọc, đang lọc' : 'Bộ lọc'}</button>}
      {total !== undefined && <span className="workspace-filter-count" role="status">{formatNumber(total)} {noun}</span>}
      {active && <button className="workspace-button" type="button" onClick={onClear}>Xóa bộ lọc</button>}
    </div>
  </div>;
}

export function SearchFilter({ label, value, placeholder = 'Tên, email hoặc mã cán bộ', problem, onChange }: {
  label: string; value: string; placeholder?: string; problem?: string; onChange: (text: string) => void;
}) {
  return <label>{label}
    <span className="workspace-search">
      <Icon name="search" size={17} />
      <input type="search" value={value} maxLength={searchMaxLength} onChange={event => onChange(event.target.value)} placeholder={placeholder}
        aria-invalid={isWrong(problem)} />
    </span>
    <FieldProblem text={problem} />
  </label>;
}

export function FacultyFilter({ faculties, value, onChange }: { faculties: readonly Choice[]; value: string; onChange: (facultyId: string) => void }) {
  return <label>Khoa
    <select value={value} onChange={event => onChange(event.target.value)}>
      <option value="">Tất cả Khoa</option>
      {faculties.map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
    </select>
  </label>;
}

/** Offers the departments of one faculty, so a faculty has to be known first. */
export function DepartmentFilter({ departments, facultyId, value, onChange }: {
  departments: readonly (Choice & { facultyId: string })[];
  facultyId: string | null;
  value: string;
  onChange: (departmentId: string) => void;
}) {
  const choices = departments.filter(department => department.facultyId === facultyId);
  const allLabel = !facultyId ? 'Chọn Khoa trước' : choices.length === 0 ? 'Khoa này chưa có Bộ môn' : 'Tất cả Bộ môn';

  return <label>Bộ môn
    <select value={value} disabled={choices.length === 0} onChange={event => onChange(event.target.value)}>
      <option value="">{allLabel}</option>
      {choices.map(department => <option value={department.id} key={department.id}>{department.name}</option>)}
    </select>
  </label>;
}
