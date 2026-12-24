import { describe, expect, test } from 'vitest';
import { createDashboardPreview } from './dashboard-demo';

const defaultFilters = { academicYear: '2026-2027', semester: '1' as const };

describe('dashboard preview data', () => {
  test('uses department names that cannot be confused with faculties', async () => {
    const signal = new AbortController().signal;
    const dean = createDashboardPreview('Dean', new Set());
    const deanSummary = await dean.gateway.getSummary(defaultFilters, signal);
    expect(deanSummary.departments).toEqual([
      { id: 'cnpm', name: 'Công nghệ phần mềm', shortName: 'Công nghệ phần mềm' },
      { id: 'httt', name: 'Hệ thống thông tin', shortName: 'Hệ thống thông tin' },
      { id: 'mang', name: 'Mạng và an toàn thông tin', shortName: 'Mạng và an toàn thông tin' },
    ]);

    const head = createDashboardPreview('DepartmentHead', new Set());
    const headSummary = await head.gateway.getSummary(defaultFilters, signal);
    expect(headSummary.scope.label).toBe('Bộ môn Công nghệ phần mềm');
  });

  test('marks teaching hours above 150% as urgent and excludes the exact 150% threshold', async () => {
    const signal = new AbortController().signal;
    const dean = createDashboardPreview('Dean', new Set());
    const warnings = await dean.gateway.getWarnings(defaultFilters, signal);

    expect(warnings.find(item => item.id === 'w-quota')).toMatchObject({
      severity: 'urgent',
      departmentId: 'cnpm',
    });
    expect(warnings.find(item => item.id === 'w-quota-threshold')).toBeUndefined();
  });
});
