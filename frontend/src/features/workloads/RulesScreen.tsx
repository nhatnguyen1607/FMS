import { useState } from 'react';
import { ConfirmDialog } from '../../shared/Dialogs';
import { formatNumber } from '../../shared/format-number';
import { FacultyFilter } from '../../shared/ListFilters';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { academicYearName } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { YearFilter } from '../../shared/YearFilter';
import { NoYears } from './NoYears';
import { countRules } from './rule-form';
import { RulesForm } from './RulesForm';
import { RulesTables } from './RulesTables';
import { useYears } from './use-years';
import type { RuleSheet } from './workloads-api';

/** The numbers of one faculty for one year. Admin IT chooses the faculty, everybody else sees the own one. */
export function RulesScreen({ active }: { active: Assignment }) {
  const isAdmin = active.role === 'Admin';
  const { semesters, years, currentYear } = useYears();
  const faculties = useServerData<{ id: string; name: string }[]>(isAdmin ? '/faculties' : null);
  const [chosenYear, setChosenYear] = useState('');
  const [facultyId, setFacultyId] = useState('');
  const [step, setStep] = useState<'edit' | 'approve' | null>(null);
  const action = useAction();
  const year = chosenYear || currentYear;
  const isReady = year !== '' && (!isAdmin || facultyId !== '');
  const path = isReady ? `/faculty-rules?academicYear=${year}${isAdmin ? `&facultyId=${facultyId}` : ''}` : null;
  const loaded = useServerData<RuleSheet>(path);
  // The sheet of the year before stays in memory while the next one loads. It must not be edited under the new heading.
  const sheet = isReady && loaded.data && String(loaded.data.academicYear) === year && (!isAdmin || loaded.data.facultyId === facultyId) ? loaded.data : null;
  const busy = action.busy || loaded.loading;

  function finish() {
    setStep(null);
    loaded.reload();
  }

  function approve() {
    void action.run({
      path: '/faculty-rules/approve', method: 'POST', body: { academicYear: Number(year), version: sheet?.version },
      success: `Đã duyệt hệ số năm học ${academicYearName(Number(year))}.`, onSuccess: finish,
    });
  }

  function closeApproval() {
    setStep(null);
    if (action.error) loaded.reload();
  }

  const counts = countRules(sheet?.rules ?? []);
  return <>
    <ScreenMessages action={action} sources={[semesters, faculties, loaded]} />
    {years.length > 0 && step !== 'edit' && <div className="workspace-toolbar rules-toolbar" role="group" aria-label="Chọn năm học">
      <div className="workspace-filters">
        <YearFilter years={years} value={year} onChange={setChosenYear} />
        {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={facultyId} onChange={setFacultyId} />}
      </div>
      {sheet && <div className="workspace-filter-meta">
        <div className="workspace-inline" role="status">
          <StatusBadge tone="success">{`${formatNumber(counts.approved)} đã duyệt`}</StatusBadge>
          <StatusBadge tone={counts.waiting > 0 ? 'warning' : 'neutral'}>{`${formatNumber(counts.waiting)} chờ duyệt`}</StatusBadge>
          <StatusBadge tone="neutral">{`${formatNumber(counts.missing)} chưa cấu hình`}</StatusBadge>
        </div>
      </div>}
    </div>}
    {semesters.data && years.length === 0 && <NoYears />}
    {isAdmin && facultyId === '' && years.length > 0 && <p className="workspace-panel workspace-empty rules-choose">Chọn một Khoa để xem hệ số.</p>}
    {sheet?.isClosed && <p className="workspace-notice tone-success rules-notice">Năm học này đã chốt giờ nên các số không thay đổi được nữa.</p>}
    {sheet && step === 'edit' && <RulesForm sheet={sheet} action={action} onDone={finish} onCancel={() => setStep(null)} />}
    {sheet && step !== 'edit' && <>
      {(sheet.canEdit || sheet.canApprove) && <div className="workspace-actions">
        {sheet.canEdit && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setStep('edit')}>
          {sheet.rules.length > 0 ? 'Sửa hệ số' : 'Nhập hệ số'}</button>}
        {sheet.canApprove && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setStep('approve')}>
          {`Duyệt ${formatNumber(counts.waiting)} số đang chờ`}</button>}
      </div>}
      <RulesTables rules={sheet.rules} />
      <p className="workspace-hint rules-quota">Định mức giờ của từng giảng viên do Phòng Tổ chức gửi, FMS chỉ hiển thị. Trưởng khoa xem ở Giờ cả năm, mỗi giảng viên xem ở Giờ của tôi.</p>
    </>}
    {isReady && !sheet && loaded.error === '' && <LoadingPanel />}
    {step === 'approve' && <ConfirmDialog heading={`Duyệt hệ số năm học ${academicYearName(Number(year))}`} confirmLabel="Duyệt" error={action.error} busy={busy} onConfirm={approve} onClose={closeApproval}>
      <p>{`${formatNumber(counts.waiting)} số đang chờ sẽ được dùng ngay để tính giờ của cả Khoa.`}</p>
      <p>Khi trọng số điểm và mức điểm đạt đều đã duyệt, các khóa luận đã đủ ba điểm sẽ có điểm cuối và kết quả. Kết quả này không đổi khi các số thay đổi về sau.</p>
    </ConfirmDialog>}
  </>;
}
