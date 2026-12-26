import { useState } from 'react';
import { fileAddress } from '../../shared/api';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { useAction } from '../../shared/use-action';
import { describeStep, syllabusStatuses } from './curriculum-api';
import type { CourseDetail, CourseProgram, SyllabusVersion } from './curriculum-api';
import { OutcomeList, SyllabusStatusBadge } from './CurriculumParts';
import { OutcomeMatrix } from './OutcomeMatrix';
import { StepDialog } from './StepDialog';
import type { SyllabusStep } from './StepDialog';
import { listOutdated } from './syllabus-form';
import { SyllabusForm } from './SyllabusForm';

export function SyllabusScreen({ courseId }: { courseId: string }) {
  const detail = useServerData<CourseDetail>(`/syllabuses/courses/${courseId}`);
  const action = useAction();
  const [chosen, setChosen] = useState<string | null>(null);
  const [writing, setWriting] = useState<'new' | 'edit' | null>(null);
  const [step, setStep] = useState<SyllabusStep | null>(null);

  if (!detail.data) return <>
    <ScreenMessages action={action} sources={[detail]} />
    {detail.loading && <LoadingPanel />}
  </>;

  const { course, versions, programs, canCreate } = detail.data;
  const shown = versions.find(version => version.id === chosen) ?? versions.at(0);

  function finish() {
    setWriting(null);
    setStep(null);
    setChosen(null);
    detail.reload();
  }

  /** After a refusal the page may be out of date, so it is loaded again. */
  function closeDialog() {
    setStep(null);
    if (action.error) detail.reload();
  }

  if (writing) return <>
    <ScreenMessages action={action} sources={[detail]} />
    <CourseHead course={course} />
    <SyllabusForm course={course} programs={programs} source={shown} edited={writing === 'edit' ? shown : undefined} action={action} onDone={finish} onCancel={() => setWriting(null)} />
  </>;

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <CourseHead course={course} />
    {versions.length > 1 && shown && <VersionPicker versions={versions} shown={shown} onChoose={setChosen} />}
    {canCreate && <div className="workspace-actions">
      <button className="workspace-button workspace-primary" type="button" onClick={() => { setChosen(null); setWriting('new'); }}>
        <Icon name="checklist" size={18} />{versions.length === 0 ? 'Tạo đề cương' : 'Tạo phiên bản mới'}
      </button>
    </div>}
    {shown ? <>
      <VersionSteps version={shown} busy={action.busy || detail.loading} onEdit={() => setWriting('edit')} onStep={setStep} />
      <VersionPanel version={shown} programs={programs} />
      <OutcomeMatrix outcomes={shown.outcomes} programs={programs} />
      <LinkedPrograms version={shown} programs={programs} />
      <HistoryPanel version={shown} />
    </> : <section className="workspace-panel" aria-label="Đề cương"><p className="workspace-empty">Học phần này chưa có đề cương.</p></section>}
    {step && shown && <StepDialog key={step} step={step} version={shown} action={action} onDone={finish} onClose={closeDialog} />}
  </>;
}

function CourseHead({ course }: { course: CourseDetail['course'] }) {
  return <section className="workspace-panel record-head" aria-label="Thông tin học phần">
    <div className="record-head-title"><h2>{course.name}</h2></div>
    <dl className="record-facts">
      <div><dt>Mã học phần</dt><dd>{course.code}</dd></div>
      <div><dt>Số tín chỉ</dt><dd>{formatNumber(course.credits)}</dd></div>
      <div><dt>Bộ môn</dt><dd>{course.departmentName}</dd></div>
      <div><dt>Khoa</dt><dd>{course.facultyName}</dd></div>
    </dl>
  </section>;
}

function VersionPicker({ versions, shown, onChoose }: { versions: readonly SyllabusVersion[]; shown: SyllabusVersion; onChoose: (id: string) => void }) {
  return <div className="version-picker" role="group" aria-label="Chọn phiên bản">
    {versions.map(version => <button type="button" className="workspace-button" key={version.id} aria-pressed={version.id === shown.id} onClick={() => onChoose(version.id)}>
      Phiên bản {version.versionNo} · {syllabusStatuses[version.status].label}
    </button>)}
  </div>;
}

function VersionSteps({ version: { can }, busy, onEdit, onStep }: { version: SyllabusVersion; busy: boolean; onEdit: () => void; onStep: (step: SyllabusStep) => void }) {
  if (!Object.values(can).some(Boolean)) return null;
  return <div className={`record-steps${can.approve && can.return ? ' is-review' : ''}`} role="group" aria-label="Xử lý đề cương">
    {can.submit && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => onStep('submit')}>Gửi duyệt</button>}
    {can.edit && <button className="workspace-button" type="button" disabled={busy} onClick={onEdit}>Sửa đề cương</button>}
    {can.approve && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => onStep('approve')}>Duyệt</button>}
    {can.return && <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => onStep('return')}>Trả lại</button>}
  </div>;
}

function VersionPanel({ version, programs }: { version: SyllabusVersion; programs: readonly CourseProgram[] }) {
  return <section className="workspace-panel version-panel" aria-label="Phiên bản đề cương">
    <div className="record-head-title"><h2>Phiên bản {version.versionNo}</h2><SyllabusStatusBadge status={version.status} /></div>
    <dl className="record-facts">
      <div><dt>Tệp đề cương</dt><dd><a className="file-link" href={fileAddress(`/syllabuses/${version.id}/file`)}><Icon name="document" size={17} />{version.fileName}</a></dd></div>
      <div><dt>Người soạn</dt><dd>{version.writtenBy}</dd></div>
      {version.changeNote && <div className="wide-fact"><dt>Nội dung thay đổi</dt><dd>{version.changeNote}</dd></div>}
    </dl>
    {version.returnReason && <p className="workspace-notice tone-danger"><strong>Lý do trả lại:</strong> {version.returnReason}</p>}
    {version.outdatedLinks > 0 && <p className="workspace-notice tone-warning"><strong>PLO đã đổi hoặc không còn áp dụng</strong> ({listOutdated(version, programs).join('; ')}). {describeOutdated(version)}</p>}
  </section>;
}

function describeOutdated({ status }: SyllabusVersion): string {
  if (status === 'APPROVED') return 'Bản đã duyệt được giữ nguyên. Hãy tạo phiên bản mới để cập nhật ma trận.';
  return status === 'DRAFT' || status === 'RETURNED' ? 'Hãy sửa ma trận trước khi gửi duyệt.' : 'Đề cương cần được trả lại để sửa ma trận.';
}

/** The programmes that can be linked now, and those this version points at. */
function LinkedPrograms({ version, programs }: { version: SyllabusVersion; programs: readonly CourseProgram[] }) {
  const linked = new Set(version.outcomes.flatMap(outcome => outcome.links));
  const shown = programs.map(program => ({ ...program, outcomes: program.outcomes.filter(outcome => outcome.isCurrent || linked.has(outcome.id)) }))
    .filter(program => program.outcomes.length > 0);
  if (shown.length === 0) return null;
  return <section className="workspace-panel" aria-label="Nội dung PLO">
    <div className="workspace-panel-header"><h2>Nội dung PLO</h2></div>
    {shown.map(program => <details className="program-outcomes" key={program.id} open={shown.length === 1}>
      <summary>{program.name} <span className="workspace-muted program-code">{program.code}</span></summary>
      <OutcomeList outcomes={program.outcomes} />
    </details>)}
  </section>;
}

function HistoryPanel({ version: { history } }: { version: SyllabusVersion }) {
  return <section className="workspace-panel" aria-label="Quá trình duyệt">
    <div className="workspace-panel-header"><h2>Quá trình duyệt</h2></div>
    <ol className="review-steps">
      {history.map(({ action, step, by, at, reason }) => {
        const isReturn = action === 'syllabus.returned';
        return <li key={at} className={isReturn ? 'is-returned' : 'is-done'}>
          <span className="review-mark"><Icon name={isReturn ? 'cross' : 'check'} size={14} /></span>
          <div><strong>{describeStep({ action, step })}</strong><p className="workspace-muted">{by ? `${by}, ` : ''}{formatTime(at)}</p>{reason && <p>{reason}</p>}</div>
        </li>;
      })}
    </ol>
  </section>;
}
