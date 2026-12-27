import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, test } from 'vitest';
import type { ServerData } from '../../shared/server-data';
import { AlertsBlock } from './AlertsBlock';
import type { AlertKey } from './dashboard-access';
import { alertSpecs } from './dashboard-sources';
import type { DashboardHighFailureAlerts, DashboardRequestItem } from './dashboard-sources';
import { highFailureAlertView } from './high-failure-alert';
import type { DashboardData } from './use-dashboard-data';

const firstCourseId = '11111111-1111-4111-8111-111111111111';
const secondCourseId = '22222222-2222-4222-8222-222222222222';
const thirdCourseId = '33333333-3333-4333-8333-333333333333';
const firstSemesterId = 'aaaa1111-1111-4111-8111-111111111111';
const secondSemesterId = 'bbbb2222-2222-4222-8222-222222222222';

const sampleAlerts: DashboardHighFailureAlerts = {
  total: 4,
  semesters: 2,
  items: [
    {
      id: firstCourseId,
      code: 'IT201',
      name: 'Cơ sở dữ liệu',
      departmentName: 'Khoa học máy tính',
      semester: { id: firstSemesterId, code: '20261' },
      failureRate: 45.5,
    },
    {
      id: secondCourseId,
      code: 'IT302',
      name: 'Mạng máy tính',
      departmentName: 'Kỹ thuật máy tính',
      semester: { id: secondSemesterId, code: '20252' },
      failureRate: 38.2,
    },
  ],
};

function loaded<T>(data: T): ServerData<T> {
  return { data, error: '', loading: false, reload: () => {} };
}

function makeDashboardData(kinds: readonly AlertKey[], highFailure: DashboardHighFailureAlerts | null): DashboardData {
  const emptyPage = { items: [], total: 0, page: 1, pageSize: 2 };
  const requestsPage = {
    items: [{
      id: 'req-1',
      code: 'DT-0001',
      title: 'Nghỉ phép',
      author: { name: 'Nguyễn Văn A' },
      createdAt: '2026-12-01T00:00:00Z',
      current: { receivedAt: '2026-12-01T00:00:00Z', overdue: true },
      cancelRequestedAt: null,
    } satisfies DashboardRequestItem],
    total: 1,
    page: 1,
    pageSize: 2,
  };
  return {
    blocks: {
      cards: [],
      chart: false,
      alerts: kinds,
      pending: [],
      week: false,
      graduationNote: false,
      syllabusReviewStatus: null,
      needsSemesters: false,
    },
    ctx: { active: { role: 'Dean', portfolio: null }, year: '2026' },
    alerts: {
      overloaded: loaded(null),
      'high-failure': loaded(highFailure),
      'overdue-requests': loaded(requestsPage),
      'overdue-plans': loaded(emptyPage),
      'overdue-councils': loaded(emptyPage),
      'late-theses': loaded(emptyPage),
      'broken-equipment': loaded(emptyPage),
      'rooms-with-broken-equipment': loaded(emptyPage),
      'advised-warned': loaded(null),
    },
    sourcesOf: (sources: ServerData<unknown>[]) => sources,
  } as unknown as DashboardData;
}

describe('high-failure alert', () => {
  test('requests /advising/grades/alerts with pageSize=2', () => {
    expect(alertSpecs['high-failure'].requestPath({ active: { role: 'Dean', portfolio: null }, year: '2026' }))
      .toBe('/advising/grades/alerts?pageSize=2');
  });

  test('maps courses with their own semester links and links all to the first semester', () => {
    expect(highFailureAlertView(sampleAlerts)).toEqual({
      total: 4,
      allHref: `/grades?highFailure=true&semesterId=${firstSemesterId}`,
      courses: [
        {
          key: `${firstCourseId}:${firstSemesterId}`,
          label: 'Cơ sở dữ liệu (IT201)',
          semesterLabel: 'Học kỳ 1, 2026–2027',
          href: `/grades/${firstCourseId}?semesterId=${firstSemesterId}`,
        },
        {
          key: `${secondCourseId}:${secondSemesterId}`,
          label: 'Mạng máy tính (IT302)',
          semesterLabel: 'Học kỳ 2, 2025–2026',
          href: `/grades/${secondCourseId}?semesterId=${secondSemesterId}`,
        },
      ],
      remainingText: 'và 2 mục khác',
      semesterHint: 'Danh sách mở ở Học kỳ 1, 2026–2027. Chọn học kỳ khác để xem phần còn lại.',
    });
  });

  test('handles exact counts, extra items, empty items, and empty totals', () => {
    expect(highFailureAlertView(null)).toBeNull();
    expect(highFailureAlertView({ total: 0, semesters: 0, items: [] })).toBeNull();
    expect(highFailureAlertView({ total: 2, semesters: 1, items: sampleAlerts.items })).toMatchObject({ remainingText: '', semesterHint: '' });

    const threeItems: DashboardHighFailureAlerts = {
      total: 5,
      semesters: 2,
      items: [
        ...sampleAlerts.items,
        {
          id: thirdCourseId,
          code: 'IT403',
          name: 'Trí tuệ nhân tạo',
          departmentName: 'Khoa học máy tính',
          semester: { id: firstSemesterId, code: '20261' },
          failureRate: 35,
        },
      ],
    };
    const capped = highFailureAlertView(threeItems);
    expect(capped?.courses).toHaveLength(2);
    expect(capped?.remainingText).toBe('và 3 mục khác');

    expect(highFailureAlertView({ total: 3, semesters: 1, items: [] })).toEqual({
      total: 3,
      allHref: '/grades?highFailure=true',
      courses: [],
      remainingText: '',
      semesterHint: '',
    });
  });

  test('renders separate links without nested anchors and leaves other alerts unchanged', () => {
    const html = renderToStaticMarkup(
      <AlertsBlock data={makeDashboardData(['high-failure', 'overdue-requests'], sampleAlerts)} onOpen={() => {}} />,
    );

    expect(html).toContain('4');
    expect(html).toContain('Học phần trượt trên 30%');
    expect(html).toContain(`href="/grades?highFailure=true&amp;semesterId=${firstSemesterId}"`);
    expect(html).toContain(`href="/grades/${firstCourseId}?semesterId=${firstSemesterId}"`);
    expect(html).toContain(`href="/grades/${secondCourseId}?semesterId=${secondSemesterId}"`);
    expect(html).toContain('Cơ sở dữ liệu (IT201)');
    expect(html).toContain('Học kỳ 1, 2026–2027');
    expect(html).toContain('Mạng máy tính (IT302)');
    expect(html).toContain('Học kỳ 2, 2025–2026');
    expect(html).toContain('và 2 mục khác');
    expect(html).not.toMatch(/<a\b[^>]*>(?:(?!<\/a>).)*<a\b/s);
    expect(html).toContain('<a href="/requests?overdue=true" class="dashboard-alert-item tone-warning">');
    expect(html).toContain('Nghỉ phép (Nguyễn Văn A)');
  });
});
