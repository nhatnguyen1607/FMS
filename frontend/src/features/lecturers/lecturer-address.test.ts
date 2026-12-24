import { expect, test } from 'vitest';
import { lecturerAddress, readLecturerAddress } from './lecturer-address';

const id = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e01';

test('writes and reads the list and a profile', () => {
  expect(readLecturerAddress(lecturerAddress(null))).toEqual({ lecturerId: null });
  expect(readLecturerAddress(lecturerAddress(id))).toEqual({ lecturerId: id });
  expect(readLecturerAddress(`/lecturers/${id}/`)).toEqual({ lecturerId: id });
});

test.each(['/lecturers/departments', '/lecturers/%E0', `/lecturers/${id}/titles`])('%s is not a person, so it opens the list', address => {
  expect(readLecturerAddress(address)).toEqual({ lecturerId: null });
});

test.each(['/', '/profile', '/lecturersx'])('%s is not about lecturers', address => {
  expect(readLecturerAddress(address)).toBeNull();
});
