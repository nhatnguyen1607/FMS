import { useState } from 'react';
import { formatNumber } from '../../shared/format-number';
import type { Role } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { StatCards } from '../../shared/StatCards';
import { useAction } from '../../shared/use-action';
import { LoadComparison } from './LoadComparison';
import { SectionForm } from './SectionForm';
import { emptySection, sectionRequest } from './section-form';
import type { SectionValues } from './section-form';
import { SectionsPanel } from './SectionsPanel';
import { needsReason } from './teaching-api';
import type { Plan, PlanDetail, PlanTotals, Section } from './teaching-api';
import { ConfirmDialog, PlanStatusBadge, ReasonDialog } from './TeachingParts';
import { notConfigured, semesterName } from './timetable';

export type SectionChange = { method: 'PUT' | 'DELETE'; path: string; body?: unknown; success: string; onSuccess?: () => void };
type Step = 'submit' | 'approve' | 'reject' | 'reopen';

const comparisonRoles: Role[] = ['Dean', 'ViceDean'];

export function PlanScreen({ planId, role }: { planId: string; role: Role }) {
  const path = `/teaching-plans/${planId}`;
  const detail = useServerData<PlanDetail>(path);
  const action = useAction();
  const [step, setStep] = useState<Step | null>(null);
  const [adding, setAdding] = useState(false);
  const [explainedId, setExplainedId] = useState<string | null>(null);
  const [assignedId, setAssignedId] = useState<string | null>(null);
  const busy = action.busy || detail.loading;

  if (!detail.data) return <>
    <ScreenMessages action={action} sources={[detail]} />
    {detail.loading && <LoadingPanel />}
  </>;

  const { plan, totals, can, sections } = detail.data;
  const assigned = detail.loading ? undefined : sections.find(({ id }) => id === assignedId);
  const toExplain = sections.find(({ id }) => id === explainedId) ?? (assigned && needsReason(assigned, sections) ? assigned : undefined);

  function changeSection({ onSuccess, ...change }: SectionChange) {
    void action.run({ ...change, onSuccess: () => { onSuccess?.(); detail.reload(); } });
  }

  function assign(section: Section, lecturer: { id: string; name: string } | null) {
    changeSection({
      method: 'PUT', path: `/course-sections/${section.id}/assignments`, body: { lecturerId: lecturer?.id ?? null },
      success: lecturer ? `Đã gán ${lecturer.name} cho lớp ${section.classCode}.` : `Đã bỏ gán lớp ${section.classCode}.`,
      onSuccess: () => setAssignedId(section.id),
    });
  }

  function closeReason() {
    setExplainedId(null);
    setAssignedId(null);
  }

  function explain(section: Section, overloadReason: string) {
    changeSection({
      method: 'PUT', path: `/course-sections/${section.id}/assignments`, body: { lecturerId: section.lecturer?.id, overloadReason },
      success: 'Đã lưu giải trình.',
    });
    closeReason();
  }

  function add(values: SectionValues) {
    void action.run({
      path: `${path}/sections`, method: 'POST', body: sectionRequest(values), success: `Đã thêm lớp ${values.classCode.trim()}.`,
      onSuccess: () => { setAdding(false); detail.reload(); },
    });
  }

  function move(next: Step, success: string, reason?: string) {
    void action.run({ path: `${path}/${next}`, method: 'POST', body: reason === undefined ? undefined : { reason }, success, onSuccess: detail.reload });
    setStep(null);
  }

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <PlanHead plan={plan} />
    <PlanNumbers totals={totals} />
    {(can.submit || can.review || can.reopen) && <div className={`plan-steps${can.review ? ' is-review' : ''}`} role="group" aria-label="Xử lý bản phân công">
      {can.submit && <>
        <button className="workspace-button workspace-primary" type="button" disabled={busy || totals.sections === 0 || totals.unassigned > 0}
          onClick={() => setStep('submit')}>Gửi Trưởng khoa</button>
        {totals.sections === 0 && <p className="workspace-hint">Chưa có lớp nào. Giáo vụ Khoa nhập lớp và lịch học trước.</p>}
        {totals.unassigned > 0 && <p className="workspace-hint">Còn {formatNumber(totals.unassigned)} lớp chưa có giảng viên nên chưa thể gửi.</p>}
      </>}
      {can.review && <>
        <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('reject')}>Từ chối</button>
        <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setStep('approve')}>Duyệt</button>
      </>}
      {can.reopen && <button className="workspace-button" type="button" disabled={busy} onClick={() => setStep('reopen')}>Mở lại bản phân công</button>}
    </div>}
    {comparisonRoles.includes(role) && <LoadComparison plan={plan} />}
    {can.editSections && adding && <section className="workspace-panel teaching-new-section">
      <div className="workspace-panel-header"><h2>Thêm lớp học phần</h2></div>
      <SectionForm departmentId={plan.departmentId} initialValues={emptySection} submitLabel="Thêm lớp" busy={busy} onSubmit={add} onCancel={() => setAdding(false)} />
    </section>}
    <SectionsPanel detail={detail.data} busy={busy} onAdd={adding ? undefined : () => setAdding(true)} onChange={changeSection} onAssign={assign}
      onExplain={section => setExplainedId(section.id)} />

    {toExplain && <ReasonDialog key={toExplain.id} heading="Giải trình vượt 150% định mức" label="Lý do" confirmLabel="Lưu giải trình" busy={busy}
      initialReason={toExplain.lecturer?.overloadReason ?? ''} onConfirm={reason => explain(toExplain, reason)} onClose={closeReason}>
      <p className="teaching-notice tone-warning"><strong>{toExplain.lecturer?.name}</strong> vượt 150% định mức giờ giảng của năm học. Cần nhập lý do trước khi gửi Trưởng khoa.</p>
    </ReasonDialog>}
    {step === 'submit' && <ConfirmDialog heading="Gửi Trưởng khoa duyệt" confirmLabel="Gửi" busy={busy} onClose={() => setStep(null)}
      onConfirm={() => move('submit', 'Đã gửi bản phân công cho Trưởng khoa.')}>
      <p>Gửi {formatNumber(totals.sections)} lớp của {plan.departmentName}. Sau khi gửi, bản phân công không sửa được cho đến khi Trưởng khoa xử lý.</p>
    </ConfirmDialog>}
    {step === 'approve' && <ConfirmDialog heading="Duyệt bản phân công" confirmLabel="Duyệt" busy={busy} onClose={() => setStep(null)}
      onConfirm={() => move('approve', 'Đã duyệt bản phân công.')}>
      <p>Duyệt {formatNumber(totals.sections)} lớp của {plan.departmentName}{totals.warnings > 0 && `, trong đó có ${formatNumber(totals.warnings)} cảnh báo`}. Tên bạn và thời điểm duyệt được ghi vào lịch sử.</p>
    </ConfirmDialog>}
    {step === 'reject' && <ReasonDialog heading="Từ chối bản phân công" label="Lý do từ chối" confirmLabel="Từ chối" danger busy={busy} onClose={() => setStep(null)}
      onConfirm={reason => move('reject', 'Đã từ chối và báo cho Trưởng Bộ môn.', reason)}>
      <p>{plan.departmentName} sẽ sửa lại rồi gửi lần nữa.</p>
    </ReasonDialog>}
    {step === 'reopen' && <ReasonDialog heading="Mở lại bản phân công" label="Lý do mở lại" confirmLabel="Mở lại" busy={busy} onClose={() => setStep(null)}
      onConfirm={reason => move('reopen', 'Đã mở lại. Bản phân công trở về bản nháp.', reason)}>
      <p>Bản đã duyệt trở về bản nháp để {plan.departmentName} sửa và gửi lại.</p>
    </ReasonDialog>}
  </>;
}

const formatTime = (time: string) =>
  new Date(time).toLocaleString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });

function PlanHead({ plan }: { plan: Plan }) {
  const reviewed = plan.reviewedAt && { by: plan.reviewerName, at: formatTime(plan.reviewedAt) };
  return <section className="workspace-panel plan-head" aria-label="Thông tin bản phân công">
    <div className="plan-head-title">
      <h2>{plan.departmentName}</h2>
      <PlanStatusBadge status={plan.status} />
    </div>
    <dl className="plan-facts">
      <div><dt>Khoa</dt><dd>{plan.facultyName}</dd></div>
      <div><dt>Học kỳ</dt><dd>{semesterName(plan.semesterCode)}</dd></div>
      <div><dt>Người trình</dt><dd>{plan.submitterName ?? <span className="workspace-muted">Chưa gửi</span>}</dd></div>
      <div><dt>Ngày gửi</dt><dd>{plan.submittedAt ? formatTime(plan.submittedAt) : <span className="workspace-muted">Chưa gửi</span>}</dd></div>
    </dl>
    {plan.reviewNote && reviewed && <p className={`teaching-notice tone-${plan.status === 'REJECTED' ? 'danger' : 'warning'}`}>
      <strong>{plan.status === 'REJECTED' ? 'Lý do từ chối' : 'Lý do mở lại'}:</strong> {plan.reviewNote} <span className="workspace-muted">({reviewed.by}, {reviewed.at})</span>
    </p>}
    {plan.status === 'DEAN_APPROVED' && reviewed && <p className="teaching-notice tone-success">{reviewed.by} đã duyệt lúc {reviewed.at}.</p>}
  </section>;
}

function describeTotalHours({ lecturers, hours }: PlanTotals): { value: string; unit?: string; detail: string } {
  if (lecturers === 0) return { value: '—', detail: 'Chưa có lớp nào được gán' };
  if (hours === null) return { value: '—', detail: `${notConfigured} hệ số quy đổi` };
  return { value: formatNumber(hours), unit: 'giờ', detail: 'Theo hệ số đã duyệt' };
}

function PlanNumbers({ totals }: { totals: PlanTotals }) {
  return <StatCards title="Số liệu của bản phân công" hideTitle items={[
    { label: 'Tổng số lớp', value: formatNumber(totals.sections), unit: 'lớp', detail: `${formatNumber(totals.students)} sinh viên`, icon: 'education' },
    { label: 'Đã có giảng viên', value: `${formatNumber(totals.sections - totals.unassigned)}/${formatNumber(totals.sections)}`, unit: 'lớp',
      detail: totals.unassigned > 0 ? `Còn ${formatNumber(totals.unassigned)} lớp chưa gán` : `${formatNumber(totals.lecturers)} giảng viên tham gia`,
      icon: 'people', tone: totals.unassigned > 0 || totals.sections === 0 ? 'info' : 'success' },
    { label: 'Tổng giờ quy đổi', icon: 'calendar', ...describeTotalHours(totals) },
    { label: 'Cảnh báo', value: formatNumber(totals.warnings), detail: totals.warnings > 0 ? 'Sai chuyên môn hoặc vượt 150%' : 'Không có cảnh báo',
      icon: 'alert', tone: totals.warnings > 0 ? 'warning' : 'success' },
  ]} />;
}
