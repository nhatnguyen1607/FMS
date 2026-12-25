import { describe, expect, test } from 'vitest';
import type { Role } from '../../shared/roles';
import { canSeePlans, hasOwnTeaching } from './teaching-access';

const training = (role: Role) => ({ role, portfolio: role === 'ViceDean' ? 'training' as const : null });
const researchViceDean = { role: 'ViceDean', portfolio: 'research' } as const;

describe('teaching access', () => {
  test.each<Role>(['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Secretary'])('%s sees the plans', role => {
    expect(canSeePlans(training(role))).toBe(true);
  });

  test('a Lecturer sees only the own timetable', () => {
    expect(canSeePlans(training('Lecturer'))).toBe(false);
    expect(hasOwnTeaching(training('Lecturer'))).toBe(true);
  });

  test('the Vice Dean for research sees nothing', () => {
    expect(canSeePlans(researchViceDean)).toBe(false);
    expect(hasOwnTeaching(researchViceDean)).toBe(false);
  });

  test.each<Role>(['Admin', 'Secretary'])('%s has no own timetable', role => {
    expect(hasOwnTeaching(training(role))).toBe(false);
  });
});
