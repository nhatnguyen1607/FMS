import { AppLink } from '../../shared/AppLink';
import { formatNumber, notConfigured } from '../../shared/format-number';
import { describeMissing } from '../../shared/faculty-numbers';
import { roleLabels } from '../../shared/roles';
import { academicYearName, semesterName } from '../../shared/semesters';
import type { ServerData } from '../../shared/server-data';
import { StatCards } from '../../shared/StatCards';
import type { StatItem } from '../../shared/StatCards';
import { findFailed, isStillLoading } from './block-state';
import type { CardKey } from './dashboard-access';
import { cardMeta, facultyRulesHref, lacksAllHours } from './dashboard-sources';
import { describeSchoolDataLoad, hoursOwnerNote, noSemestersText, rulesLinkLabel, targetOwnerNote } from './dashboard-words';
import { pendingTotal } from './pending-rows';
import type { DashboardData } from './use-dashboard-data';

type CardContent = Pick<StatItem, 'value' | 'unit' | 'detail' | 'tone'> & { needsRules?: boolean };

const people = roleLabels.Lecturer.toLocaleLowerCase('vi-VN');
const join = (parts: (string | false)[]) => parts.filter(Boolean).join(' · ');

function scrollTo(anchor: string) {
  const section = document.getElementById(anchor.slice(1));
  section?.scrollIntoView({ block: 'start' });
  section?.focus({ preventScroll: true });
}

export function DashboardCards({ data, onOpen }: { data: DashboardData; onOpen: (href: string) => void }) {
  const { blocks, year, semesters } = data;
  if (blocks.cards.length === 0) return null;
  const yearLabel = year && `Năm học ${academicYearName(Number(year))}`;
  const rulesHref = facultyRulesHref();

  /** Shows one answer of the server, or that it is on its way, missing or refused. */
  function show<T>(key: CardKey, source: ServerData<T>, describe: (loaded: T) => CardContent, needsYear = false): StatItem {
    const { openHref, ...meta } = cardMeta[key];
    const href = openHref(year);
    const base: StatItem = { ...meta, key, value: '', detail: '', href, onFollow: () => href.startsWith('#') ? scrollTo(href) : onOpen(href) };
    const [failed] = findFailed(needsYear ? [semesters, source] : [source]);
    if (failed) return { ...base, error: failed.error, onRetry: failed.reload };
    if (needsYear && semesters.data?.length === 0) return { ...base, value: '—', detail: noSemestersText };
    if (source.data === null) return { ...base, loading: true };
    const { needsRules, ...content } = describe(source.data);
    return { ...base, ...content, extra: needsRules && <AppLink href={rulesHref} onFollow={() => onOpen(rulesHref)}>{rulesLinkLabel}</AppLink> };
  }

  const cards: Record<CardKey, () => StatItem> = {
    'teaching-hours': () => show('teaching-hours', data.workloads, ({ faculty }) => {
      if (!faculty || faculty.teaching.percent === null) return { value: notConfigured, detail: join([yearLabel, hoursOwnerNote]), needsRules: true };
      const { percent, incomplete } = faculty.teaching;
      return {
        value: `${formatNumber(percent)}%`,
        detail: join([yearLabel, `${formatNumber(faculty.short)} ${people} thiếu giờ`, incomplete > 0 && `${formatNumber(incomplete)} chưa đủ số liệu`]),
      };
    }, true),
    'missing-hours': () => show('missing-hours', data.workloads, ({ counts: { missingHours, below, met, incomplete } }) => {
      if (below + met === 0) return { value: notConfigured, detail: join([yearLabel, hoursOwnerNote]) };
      return {
        value: formatNumber(missingHours), unit: 'giờ',
        detail: join([yearLabel, `${formatNumber(below)} ${people} thiếu giờ`, incomplete > 0 && `${formatNumber(incomplete)} chưa đủ số liệu`]),
      };
    }, true),
    'indexed-papers': () => show('indexed-papers', data.indexedPapers, ({ total }) => {
      const { data: sheet, error } = data.facultyRules;
      const target = sheet?.rules.find(({ rule, approvedAt }) => rule.code === 'INDEXED_PAPER_TARGET' && approvedAt !== null)?.rule.value;
      const describeTarget = () => {
        if (target !== undefined) return `Chỉ tiêu ${formatNumber(target)} bài`;
        if (sheet) return `Chỉ tiêu: ${notConfigured} (${targetOwnerNote})`;
        return error ? 'Chưa tải được chỉ tiêu' : 'Đang tải chỉ tiêu…';
      };
      return { value: formatNumber(total), unit: 'bài', detail: join([yearLabel, describeTarget()]), needsRules: sheet !== null && target === undefined };
    }, true),
    'warned-students': () => show('warned-students', data.warnedStudents, ({ total, counts: { students }, semester }) => {
      if (!semester) return { value: '—', detail: 'Chưa nhận được kết quả học tập từ Phòng Đào tạo.' };
      const share = students > 0 && `${formatNumber(Math.round(total / students * 1000) / 10)}% của ${formatNumber(students)} sinh viên`;
      return { value: formatNumber(total), detail: join([semesterName(semester.code), share]) };
    }),
    'warned-classes': () => show('warned-classes', data.warnedClasses, ({ counts: { warned, warnedClasses } }) => ({
      value: formatNumber(warned ?? 0), detail: `Ở ${formatNumber(warnedClasses ?? 0)} lớp sinh viên, học kỳ gần nhất có kết quả`,
    })),
    'pending-approvals': () => {
      const sources = data.sourcesOf(blocks.pending.map(kind => data.pending[kind]), blocks.pending.includes('faculty-rules'));
      const failed = findFailed(sources);
      const totals = blocks.pending.map(kind => pendingTotal(kind, data.pending));
      // The number is only true when every kind has answered.
      const merged: ServerData<number[]> = {
        data: failed.length > 0 || sources.some(isStillLoading) ? null : totals,
        error: failed[0]?.error ?? '', loading: false, reload: () => failed.forEach(source => source.reload()),
      };
      return show('pending-approvals', merged, amounts => ({
        value: formatNumber(amounts.reduce((sum, amount) => sum + amount, 0)), unit: 'hồ sơ',
        detail: amounts.some(amount => amount > 0) ? `Thuộc ${formatNumber(amounts.filter(amount => amount > 0).length)} loại hồ sơ` : 'Không có hồ sơ nào đang chờ',
      }));
    },
    'my-workload': () => show('my-workload', data.myWorkload, ({ numbers, missingHours, missing }) => {
      const { teachingHours, thesisHours, teachingQuota, reductionHours } = numbers;
      if (missingHours === null || teachingHours === null || thesisHours === null || teachingQuota === null || reductionHours === null)
        return { value: notConfigured, detail: join([yearLabel, missing.length > 0 ? `Còn thiếu: ${describeMissing(missing)}` : hoursOwnerNote]) };
      return {
        value: formatNumber(teachingHours + thesisHours), unit: `/ ${formatNumber(teachingQuota - reductionHours)} giờ`,
        detail: join([yearLabel, missingHours > 0 ? `Còn thiếu ${formatNumber(missingHours)} giờ` : 'Đã đủ giờ giảng dạy']),
      };
    }, true),
    'my-requests': () => show('my-requests', data.myRequests, ({ total }) => ({
      value: formatNumber(total), unit: 'đơn', detail: total > 0 ? 'Đang ở bước duyệt' : 'Không có đơn nào đang chờ',
    })),
    'unassigned-users': () => show('unassigned-users', data.unassignedUsers, ({ total }) => ({
      value: formatNumber(total),
      unit: 'người',
      detail: total > 0 ? 'Tài khoản chưa có vai trò trong FMS' : 'Không có tài khoản nào chưa có vai trò',
    })),
    'missing-people': () => show('missing-people', data.schoolData, ({ missingPeople }) => ({
      value: formatNumber(missingPeople),
      unit: 'người',
      detail: missingPeople > 0 ? 'Còn quyền nhưng không có trong danh sách nhân sự mới nhất' : 'Khớp danh sách nhân sự mới nhất',
      tone: missingPeople > 0 ? 'danger' : 'info',
    })),
    'broken-rooms': () => show('broken-rooms', data.brokenRooms, ({ total }) => ({
      value: formatNumber(total),
      unit: 'phòng',
      detail: total > 0 ? 'Đang có thiết bị hỏng hoặc được báo hỏng' : 'Không có phòng nào có thiết bị hỏng',
    })),
    'school-data-load': () => show('school-data-load', data.schoolData, ({ items }) => describeSchoolDataLoad(items)),
  };

  // The chart says once that the hours cannot be counted yet.
  const saidByChart = blocks.chart && data.workloads.data !== null && lacksAllHours(data.workloads.data);
  const shown = blocks.cards.filter(key => !(saidByChart && (key === 'teaching-hours' || key === 'missing-hours')));

  return <StatCards title="Chỉ số tổng quan" hideTitle className="dashboard-block dashboard-cards" items={shown.map(key => cards[key]())} />;
}
