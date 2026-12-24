import { expect, test } from 'vitest';
import { roleBadgeTone } from './role-badge';

test('assigns info tone to leadership/admin roles and neutral to others', () => {
  expect(roleBadgeTone('Admin')).toBe('info');
  expect(roleBadgeTone('Dean')).toBe('info');
  expect(roleBadgeTone('ViceDean')).toBe('info');
  expect(roleBadgeTone('DepartmentHead')).toBe('neutral');
  expect(roleBadgeTone('Lecturer')).toBe('neutral');
  expect(roleBadgeTone('Secretary')).toBe('neutral');
});
