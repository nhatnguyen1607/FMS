import { semesterName } from './semesters';
import type { Semester } from './semesters';

export function SemesterFilter({ semesters, value, allLabel, onChange }: {
  semesters: readonly Semester[];
  value: string;
  allLabel?: string;
  onChange: (semesterId: string) => void;
}) {
  return <label className="workspace-semester-filter">Học kỳ
    <select value={value} onChange={event => onChange(event.target.value)}>
      {allLabel && <option value="">{allLabel}</option>}
      {semesters.map(({ id, code }) => <option value={id} key={id}>{semesterName(code)}</option>)}
    </select>
  </label>;
}
