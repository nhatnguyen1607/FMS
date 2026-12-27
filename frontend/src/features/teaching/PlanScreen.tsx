import { useState } from 'react';
import { nameWithCode } from '../../shared/names';
import { ConfirmDialog, ReasonDialog } from '../../shared/Dialogs';
import { ExportButton } from '../../shared/ExportButton';
import { formatNumber, notConfigured } from '../../shared/format-number';
import type { Role } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatTime, semesterName } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { ServerData } from '../../shared/server-data';
import { StatCards } from '../../shared/StatCards';
import { useAction } from '../../shared/use-action';
import { useVersionConflict } from '../../shared/version-conflict';
import { VersionConflictNotice } from '../../shared/VersionConflictNotice';
import { LoadComparison } from './LoadComparison';
import { planExportPath } from './plans-query';
import { SectionsPanel } from './SectionsPanel';
import { canExportPlan } from './teaching-access';
import { describeSubmitObstacle, needsReason } from './teaching-api';
import type { Plan, PlanDetail, PlanTotals, SchoolChange, Section } from './teaching-api';
import { PlanStatusBadge } from './TeachingParts';
import { describeSchoolChange } from './timetable';

type Step = 'submit' | 'approve' | 'reject' | 'reopen';
type ActiveDialog =
  | { key: string; kind: 'explain'; section: Section }
  | { key: string; kind: 'replace'; section: Section; lecturer: { id: string; name: string } }
  | { key: string; kind: 'step'; step: Step };

const comparisonRoles: Role[] = ['Dean', 'ViceDean'];

export function PlanScreen({ planId, role }: { planId: string; role: Role }) {
  const path = `/teaching-plans/${planId}`;
  const detail = useServerData<PlanDetail>(path);
  const action = useAction();
  const [step, setStep] = useState<Step | null>(null);
  const [explainedId, setExplainedId] = useState<string | null>(null);
  const [assigned, setAssigned] = useState<{ id: string; afterVersion: string } | null>(null);
  const [replacement, setReplacement] = useState<{ section: Section; lecturer: { id: string; name: string } } | null>(null);
  const inline = useVersionConflict(detail.data?.plan.version ?? null, action.error, detail);
  const busy = action.busy || detail.loading;

  if (!detail.data) return <>
    <ScreenMessages action={action} sources={[detail]} />
    {detail.loading && <LoadingPanel />}
  </>;

  const { plan, totals, can, sections, schoolChanges } = detail.data;
  const assignedSection = assigned && plan.version !== assigned.afterVersion ? sections.find(({ id }) => id === assigned.id) : undefined;
  const toExplain = sections.find(({ id }) => id === explainedId) ?? (assignedSection && needsReason(assignedSection, sections) ? assignedSection : undefined);

  const dialog: ActiveDialog | null = toExplain
    ? { key: `explain:${toExplain.id}`, kind: 'explain', section: toExplain }
    : replacement
      ? { key: `replace:${replacement.section.id}:${replacement.lecturer.id}`, kind: 'replace', ...replacement }
      : step
        ? { key: `step:${step}`, kind: 'step', step }
        : null;

  function assign(section: Section, lecturer: { id: string; name: string } | null) {
    inline.start();
    void action.run({
      method: 'PUT',
      path: `/course-sections/${section.id}/assignments`,
      body: { lecturerId: lecturer?.id ?? null, version: plan.version },
      success: lecturer ? `Đã gán ${lecturer.name} cho lớp ${nameWithCode(section.course.name, section.classCode)}.` : `Đã bỏ gán lớp ${nameWithCode(section.course.name, section.classCode)}.`,
      onSuccess: () => {
        inline.clear();
        setAssigned({ id: section.id, afterVersion: plan.version });
        detail.reload();
      },
    });
  }

  function clearDialog() {
    setExplainedId(null);
    setAssigned(null);
    setReplacement(null);
    setStep(null);
  }

  function finishDialog() {
    clearDialog();
    detail.reload();
  }

  function closeDialog() {
    clearDialog();
    if (action.error) detail.reload();
  }

  function openStep(next: Step) {
    inline.clear();
    setStep(next);
  }

  function openExplain(sectionId: string) {
    inline.clear();
    setExplainedId(sectionId);
  }

  function openReplace(section: Section, lecturer: { id: string; name: string }) {
    inline.clear();
    setReplacement({ section, lecturer });
  }

  const submitObstacle = describeSubmitObstacle(detail.data);
  const hideTopError = dialog !== null || inline.view.kind === 'conflict' || inline.view.kind === 'reloaded';

  return <>
    <ScreenMessages action={{ notice: action.notice, error: hideTopError ? '' : action.error }} sources={[detail]} />
    {dialog === null && <div className="plan-conflict">
      <VersionConflictNotice conflict={inline}>Đã tải trạng thái mới của bản phân công.</VersionConflictNotice>
    </div>}
    {canExportPlan(role) && <div className="workspace-actions">
      <ExportButton path={planExportPath(plan.id)} fallbackName={`phan-cong-${plan.semesterCode}.xlsx`} />
    </div>}
    <PlanHead plan={plan} />
    {schoolChanges.length > 0 && <SchoolChangeNotice plan={plan} sections={sections} changes={schoolChanges} />}
    <PlanNumbers totals={totals} />
    {(can.submit || can.review || can.reopen) && <div className={`record-steps${can.review ? ' is-review' : ''}`} role="group" aria-label="Xử lý bản phân công">
      {can.submit && <>
        <button className="workspace-button workspace-primary" type="button" disabled={busy || submitObstacle !== null}
          onClick={() => openStep('submit')}>Gửi Trưởng khoa</button>
        {submitObstacle && <p className="workspace-hint">{submitObstacle}</p>}
      </>}
      {can.review && <>
        <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => openStep('reject')}>Từ chối</button>
        <button className="workspace-button workspace-primary" type="button" disabled={busy || schoolChanges.length > 0} onClick={() => openStep('approve')}>Duyệt</button>
      </>}
      {can.reopen && <button className="workspace-button" type="button" disabled={busy} onClick={() => openStep('reopen')}>Mở lại bản phân công</button>}
    </div>}
    {comparisonRoles.includes(role) && <LoadComparison plan={plan} />}
    <SectionsPanel detail={detail.data} busy={busy} onAssign={assign} onReplace={openReplace} onExplain={section => openExplain(section.id)} />

    {dialog && <PlanDialog
      key={dialog.key}
      dialog={dialog}
      plan={plan}
      totals={totals}
      detail={detail}
      action={action}
      onExplainStart={setExplainedId}
      onDone={finishDialog}
      onClose={closeDialog} />}
  </>;
}

function PlanDialog({ dialog, plan, totals, detail, action, onExplainStart, onDone, onClose }: {
  dialog: ActiveDialog;
  plan: Plan;
  totals: PlanTotals;
  detail: ServerData<PlanDetail>;
  action: ReturnType<typeof useAction>;
  onExplainStart: (sectionId: string) => void;
  onDone: () => void;
  onClose: () => void;
}) {
  const conflict = useVersionConflict(plan.version, action.error, detail);
  const busy = action.busy || detail.loading;
  const shared = { busy, error: conflict.refusal, onClose };

  const conflictNotice = <VersionConflictNotice conflict={conflict} />;

  function send(request: { path: string; method: 'POST' | 'PUT'; body: unknown; success: string }) {
    conflict.start();
    void action.run({ ...request, onSuccess: onDone });
  }

  function move(next: Step, success: string, reason?: string) {
    send({ path: `/teaching-plans/${plan.id}/${next}`, method: 'POST', body: { reason, version: plan.version }, success });
  }

  if (dialog.kind === 'explain') {
    const { section } = dialog;
    return <ReasonDialog heading="Giải trình vượt 150% định mức" label="Lý do" confirmLabel="Lưu giải trình"
      initialReason={section.lecturer?.overloadReason ?? ''} {...shared}
      onConfirm={reason => {
        onExplainStart(section.id);
        send({
          method: 'PUT',
          path: `/course-sections/${section.id}/assignments`,
          body: { lecturerId: section.lecturer?.id ?? null, overloadReason: reason, version: plan.version },
          success: 'Đã lưu giải trình.',
        });
      }}>
      <p className="workspace-notice tone-warning"><strong>{section.lecturer?.name}</strong> vượt 150% định mức giờ giảng của năm học. Cần nhập lý do trước khi gửi Trưởng khoa.</p>
      {conflictNotice}
    </ReasonDialog>;
  }

  if (dialog.kind === 'replace') {
    const { section, lecturer } = dialog;
    return <ReasonDialog heading="Đổi giảng viên của một lớp" label="Lý do đổi" confirmLabel="Đổi giảng viên" {...shared}
      onConfirm={reason => send({
        method: 'POST',
        path: `/course-sections/${section.id}/replace-lecturer`,
        body: { lecturerId: lecturer.id, reason, version: plan.version },
        success: `Đã đổi lớp ${nameWithCode(section.course.name, section.classCode)} sang ${lecturer.name} và báo cho những người liên quan.`,
      })}>
      <p>Lớp {nameWithCode(section.course.name, section.classCode)} chuyển
        {section.lecturer && <> từ <strong>{section.lecturer.name}</strong></>} sang <strong>{lecturer.name}</strong>. Các lớp khác giữ nguyên trạng thái đã duyệt. Hai giảng viên và Trưởng Bộ môn nhận được thông báo.</p>
      {conflictNotice}
    </ReasonDialog>;
  }

  if (dialog.step === 'submit') {
    return <ConfirmDialog heading="Gửi Trưởng khoa duyệt" confirmLabel="Gửi" {...shared}
      onConfirm={() => move('submit', 'Đã gửi bản phân công cho Trưởng khoa.')}>
      <p>Gửi {formatNumber(totals.sections)} lớp của {plan.departmentName}. Sau khi gửi, bản phân công không sửa được cho đến khi Trưởng khoa xử lý.</p>
      {conflictNotice}
    </ConfirmDialog>;
  }

  if (dialog.step === 'approve') {
    return <ConfirmDialog heading="Duyệt bản phân công" confirmLabel="Duyệt" {...shared}
      onConfirm={() => move('approve', 'Đã duyệt bản phân công.')}>
      <p>Duyệt {formatNumber(totals.sections)} lớp của {plan.departmentName}{totals.warnings > 0 && `, trong đó có ${formatNumber(totals.warnings)} cảnh báo`}. Tên bạn và thời điểm duyệt được ghi vào lịch sử.</p>
      {conflictNotice}
    </ConfirmDialog>;
  }

  if (dialog.step === 'reject') {
    return <ReasonDialog heading="Từ chối bản phân công" label="Lý do từ chối" confirmLabel="Từ chối" danger {...shared}
      onConfirm={reason => move('reject', 'Đã từ chối và báo cho Trưởng Bộ môn.', reason)}>
      <p>{plan.departmentName} sẽ sửa lại rồi gửi lần nữa.</p>
      {conflictNotice}
    </ReasonDialog>;
  }

  return <ReasonDialog heading="Mở lại bản phân công" label="Lý do mở lại" confirmLabel="Mở lại" {...shared}
    onConfirm={reason => move('reopen', 'Đã mở lại. Bản phân công trở về bản nháp.', reason)}>
    <p>Bản đã duyệt trở về bản nháp để {plan.departmentName} sửa và gửi lại. Nếu chỉ đổi giảng viên một lớp, hãy bấm Đổi ở lớp đó để không phải mở lại cả bản.</p>
    {conflictNotice}
  </ReasonDialog>;
}

function PlanHead({ plan }: { plan: Plan }) {
  const reviewed = plan.reviewedAt && { by: plan.reviewerName, at: formatTime(plan.reviewedAt) };
  return <section className="workspace-panel record-head" aria-label="Thông tin bản phân công">
    <div className="record-head-title">
      <h2>{plan.departmentName}</h2>
      <PlanStatusBadge status={plan.status} />
    </div>
    <dl className="record-facts">
      <div><dt>Khoa</dt><dd>{plan.facultyName}</dd></div>
      <div><dt>Học kỳ</dt><dd>{semesterName(plan.semesterCode)}</dd></div>
      <div><dt>Người trình</dt><dd>{plan.submitterName ?? <span className="workspace-muted">Chưa gửi</span>}</dd></div>
      <div><dt>Ngày gửi</dt><dd>{plan.submittedAt ? formatTime(plan.submittedAt) : <span className="workspace-muted">Chưa gửi</span>}</dd></div>
    </dl>
    {plan.reviewNote && reviewed && <p className={`workspace-notice tone-${plan.status === 'REJECTED' ? 'danger' : 'warning'}`}>
      <strong>{plan.status === 'REJECTED' ? 'Lý do từ chối' : 'Lý do mở lại'}:</strong> {plan.reviewNote} <span className="workspace-muted">({reviewed.by}, {reviewed.at})</span>
    </p>}
    {plan.status === 'DEAN_APPROVED' && reviewed && <p className="workspace-notice tone-success">{reviewed.by} đã duyệt lúc {reviewed.at}.</p>}
  </section>;
}

const schoolChangeAdvice: Record<Plan['status'], string> = {
  DRAFT: 'Bỏ gán giảng viên khỏi các lớp này, lớp sẽ tự rời bản phân công.',
  REJECTED: 'Bỏ gán giảng viên khỏi các lớp này, lớp sẽ tự rời bản phân công.',
  DEPT_PROPOSED: 'Bản đã gửi được giữ nguyên. Trưởng khoa từ chối để Bộ môn xem lại theo dữ liệu mới.',
  DEAN_APPROVED: 'Bản đã duyệt được giữ nguyên. Trưởng khoa mở lại nếu cần cập nhật theo dữ liệu mới.',
  SYNCED_SIS: 'Bản đã chuyển được giữ nguyên.',
};

function SchoolChangeNotice({ plan, changes, sections }: { plan: Plan; changes: SchoolChange[]; sections: readonly Section[] }) {
  const courseNames = new Map(sections.map(section => [section.classCode, section.course.name]));
  return <section className="workspace-notice tone-warning plan-school-changes" aria-label="Thay đổi từ Phòng Đào tạo">
    <p><strong>Phòng Đào tạo đã đổi dữ liệu của {formatNumber(changes.length)} lớp.</strong> {schoolChangeAdvice[plan.status]}</p>
    <ul>{changes.map(change => <li key={change.classCode}><strong>{nameWithCode(courseNames.get(change.classCode), change.classCode)}</strong>, {describeSchoolChange(change)}</li>)}</ul>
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
    { label: 'Cảnh báo', value: formatNumber(totals.warnings), detail: totals.warnings > 0 ? 'Sai chuyên môn, vượt 150% hoặc trùng lịch' : 'Không có cảnh báo',
      icon: 'alert', tone: totals.warnings > 0 ? 'warning' : 'success' },
  ]} />;
}
