export type Semester = { id: string; code: string; academicYear: number; startsOn: string; endsOn: string };

/** For example `20261` becomes "Học kỳ 1, 2026–2027". */
export function semesterName(code: string): string {
  const year = Number(code.slice(0, 4));
  return `Học kỳ ${code.slice(4)}, ${academicYearName(year)}`;
}

/** An academic year is named by the year it starts in. */
export function academicYearName(year: number): string {
  return `${year}–${year + 1}`;
}

/** The academic years that have a semester, the newest first. */
export function academicYears(semesters: readonly Semester[]): number[] {
  return [...new Set(semesters.map(semester => semester.academicYear))].sort((a, b) => b - a);
}

export function formatDay(day: string): string {
  return day.split('-').reverse().join('/');
}

/** The latest semester that has started, or the first one when none has. */
export function currentSemester(semesters: readonly Semester[], today: string): Semester | undefined {
  const byStart = [...semesters].sort((a, b) => a.startsOn.localeCompare(b.startsOn));
  return byStart.filter(semester => semester.startsOn <= today).at(-1) ?? byStart[0];
}

/** The day in Vietnam, as the backend counts it. */
export function todayText(): string {
  return new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
}

export function formatTime(time: string): string {
  return new Date(time).toLocaleString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}
