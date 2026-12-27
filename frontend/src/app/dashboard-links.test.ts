import { describe, expect, test } from 'vitest';
import { emptyPeopleQuery } from '../features/auth/administration/people-query';
import { emptyClassesQuery, emptyGradesQuery, emptyResultsQuery } from '../features/advising/advising-query';
import { emptySyllabusesQuery } from '../features/curriculum/syllabuses-query';
import { dashboardAddressesFor } from '../features/dashboard/dashboard-sources';
import { emptyRequestsQuery } from '../features/eoffice/eoffice-query';
import { emptyBookingsQuery, emptyReportsQuery, emptyRoomsQuery } from '../features/labs/labs-query';
import { emptyOutputsQuery } from '../features/research/research-query';
import { emptyConferencesQuery, emptyProjectsQuery } from '../features/student-research/student-research-query';
import { emptyPlansQuery } from '../features/teaching/plans-query';
import { emptyCouncilsQuery, emptyThesesQuery } from '../features/theses/theses-query';
import { emptyWorkloadsQuery } from '../features/workloads/workloads-api';
import { readAddressQuery } from '../shared/address-query';
import type { AddressQuery } from '../shared/address-query';
import type { ActiveRole } from '../shared/session';
import { keepsAddressFilters, readView, resolveView } from './navigation';

const deptId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e09';

const allRoles: readonly ActiveRole[] = [
  { role: 'Admin', portfolio: null },
  { role: 'Dean', portfolio: null },
  { role: 'ViceDean', portfolio: 'training' },
  { role: 'ViceDean', portfolio: 'research' },
  { role: 'ViceDean', portfolio: 'facilities' },
  { role: 'ViceDean', portfolio: null },
  { role: 'DepartmentHead', portfolio: null },
  { role: 'Secretary', portfolio: null },
  { role: 'Lecturer', portfolio: null },
];

const emptyQueries: Record<string, AddressQuery> = {
  workloads: emptyWorkloadsQuery,
  outputs: emptyOutputsQuery,
  'student-results': emptyResultsQuery,
  'student-classes': emptyClassesQuery,
  grades: emptyGradesQuery,
  requests: emptyRequestsQuery,
  'my-requests': emptyRequestsQuery,
  plans: emptyPlansQuery,
  councils: emptyCouncilsQuery,
  theses: emptyThesesQuery,
  'equipment-reports': emptyReportsQuery,
  syllabuses: emptySyllabusesQuery,
  'student-projects': emptyProjectsQuery,
  conferences: emptyConferencesQuery,
  'lab-bookings': emptyBookingsQuery,
  labs: emptyRoomsQuery,
  administration: emptyPeopleQuery,
};

describe('dashboard links', () => {
  test.each(allRoles)('every dashboard address for %o opens an allowed screen and preserves filters', active => {
    const addresses = dashboardAddressesFor(active, '2026', deptId);
    expect(addresses.length).toBeGreaterThan(0);

    for (const href of addresses) {
      const queryIndex = href.indexOf('?');
      const pathname = queryIndex >= 0 ? href.slice(0, queryIndex) : href;
      const search = queryIndex >= 0 ? href.slice(queryIndex) : '';
      const requested = readView(pathname, null, search);
      const resolved = resolveView(active, requested);

      expect(resolved.area, `${href} for ${active.role}/${active.portfolio}`).toBe(requested.area);
      if (resolved.area === 'administration') expect(resolved.tab, href).toBe(new URLSearchParams(search).get('tab'));
      if (search !== '' && !(resolved.area === 'administration' && resolved.tab !== 'people')) {
        expect(keepsAddressFilters(resolved), `${href} keeps filters`).toBe(true);
        const template = emptyQueries[resolved.area];
        expect(template, `missing query template for ${resolved.area}`).toBeDefined();
        const parsed = readAddressQuery(search, template);
        const params = new URLSearchParams(search);
        for (const [key, value] of params.entries()) {
          if (resolved.area === 'administration' && key === 'tab') continue;
          expect(parsed[key], `${href} param ${key}`).toBe(value);
        }
      }
    }
  });
});
