import { academicYears, currentSemester, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';

/** The academic years that the training office sent, and the one that is running. */
export function useYears() {
  const semesters = useServerData<Semester[]>('/semesters');
  const known = semesters.data ?? [];
  return { semesters, years: academicYears(known), currentYear: String(currentSemester(known, todayText())?.academicYear ?? '') };
}
