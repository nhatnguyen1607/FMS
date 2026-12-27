import { describe, expect, test } from 'vitest';
import type { Role } from '../../shared/roles';
import { canExportPlan, canSeePlans, hasOwnTeaching } from './teaching-access';

const training = (role: Role) => ({ role, portfolio: role === 'ViceDean' ? 'training' as const : null });
const researchViceDean = { role: 'ViceDean', portfolio: 'research' } as const;

describe('teaching access', () => {
  test.each<Role>(['Dean', 'ViceDean', 'DepartmentHead', 'Secretary'])('%s sees the plans', role => {
    expect(canSeePlans(training(role))).toBe(true);
  });

  test('a Lecturer sees only the own timetable', () => {
    expect(canSeePlans(training('Lecturer'))).toBe(false);
    expect(hasOwnTeaching('Lecturer')).toBe(true);
  });

  test('Admin IT sees no plans', () => expect(canSeePlans(training('Admin'))).toBe(false));

  test('the Vice Dean for research sees no plans but still has own teaching', () => {
    expect(canSeePlans(researchViceDean)).toBe(false);
    expect(hasOwnTeaching('ViceDean')).toBe(true);
  });

  test.each<Role>(['Dean', 'ViceDean', 'DepartmentHead', 'Lecturer'])('%s has own timetable', role => {
    expect(hasOwnTeaching(role)).toBe(true);
  });

  test.each<Role>(['Admin', 'Secretary'])('%s has no own timetable', role => {
    expect(hasOwnTeaching(role)).toBe(false);
  });

  test('only Dean and Secretary can export a teaching plan', () => {
    const roles: Role[] = ['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Secretary', 'Lecturer'];
    expect(roles.filter(canExportPlan)).toEqual(['Dean', 'Secretary']);
  });
});
