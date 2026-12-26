import { semesterName } from './semesters';
import type { Semester } from './semesters';

export function SemesterFilter({ semesters, value, allLabel, disabled, onChange }: {
  semesters: readonly Semester[];
  value: string;
  allLabel?: string;
  disabled?: boolean;
  onChange: (semesterId: string) => void;
}) {
  return <label className="workspace-semester-filter">Học kỳ
    <select value={value} disabled={disabled} onChange={event => onChange(event.target.value)}>
      {allLabel && <option value="">{allLabel}</option>}
      {semesters.map(({ id, code }) => <option value={id} key={id}>{semesterName(code)}</option>)}
    </select>
  </label>;
}
