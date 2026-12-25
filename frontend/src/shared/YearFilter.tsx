import { academicYearName } from './semesters';

export function YearFilter({ years, value, allLabel, onChange }: { years: readonly number[]; value: string; allLabel?: string; onChange: (year: string) => void }) {
  return <label>Năm học
    <select value={value} onChange={event => onChange(event.target.value)}>
      {allLabel && <option value="">{allLabel}</option>}
      {years.map(year => <option value={year} key={year}>{academicYearName(year)}</option>)}
    </select>
  </label>;
}
