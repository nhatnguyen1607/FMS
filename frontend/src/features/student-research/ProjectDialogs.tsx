import { useState } from 'react';
import { FormDialog } from '../../shared/Dialogs';
import { FieldProblem, GroupProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { studentResearchStateLabels } from '../../shared/student-research-words';
import type { ProjectResult } from '../../shared/student-research-words';
import { useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import type { StudentProjectDetail } from './student-research-api';
import { checkCorrection, checkPdfField, checkProjectResult, correctionBody, projectReportBody, projectResultBody } from './student-research-forms';
import type { CorrectionDraft } from './student-research-forms';

export type ProjectActionStep = 'report' | 'result' | 'correction';

export function ProjectDialogs({ step, detail, action, onDone, onClose }: {
  step: ProjectActionStep;
  detail: StudentProjectDetail;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  if (step === 'report') {
    return <ReportDialog detail={detail} action={action} onDone={onDone} onClose={onClose} />;
  }
  if (step === 'correction' && (detail.state === 'PASSED' || detail.state === 'FAILED')) {
    return <CorrectionDialog detail={detail} recorded={detail.state} action={action} onDone={onDone} onClose={onClose} />;
  }
  return <ResultDialog detail={detail} action={action} onDone={onDone} onClose={onClose} />;
}

function ReportDialog({ detail, action, onDone, onClose }: {
  detail: StudentProjectDetail;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const replacing = detail.reportFile !== null;
  const [file, setFile] = useState<File | null>(null);
  const { form, problems, check } = useFormProblems(checkPdfField(file));
  const releaseChanges = useUnsavedForm(file?.name ?? '');
  const [sent, setSent] = useState(false);

  function submit() {
    if (!check() || !file) return;
    setSent(true);
    void action.run({
      path: `/student-projects/${detail.id}/report`,
      method: 'POST',
      body: projectReportBody(file, detail.version),
      success: replacing ? 'Đã thay báo cáo nghiệm thu.' : 'Đã nộp báo cáo nghiệm thu.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  return <FormDialog
    heading={replacing ? 'Thay báo cáo' : 'Nộp báo cáo'}
    confirmLabel={action.busy ? 'Đang tải…' : replacing ? 'Thay báo cáo' : 'Nộp báo cáo'}
    busy={action.busy}
    error={sent ? action.error : ''}
    formRef={form}
    onSubmit={submit}
    onClose={onClose}>
    <p>Đề tài: <strong>{detail.title}</strong></p>
    <label>{detail.reportFile ? `Báo cáo mới (PDF), sẽ thay ${detail.reportFile.name}` : 'Báo cáo nghiệm thu (PDF)'}
      <input
        type="file"
        accept="application/pdf,.pdf"
        disabled={action.busy}
        aria-invalid={isWrong(problems.file)}
        onChange={event => setFile(event.target.files?.[0] ?? null)} />
      <FieldProblem text={problems.file} />
    </label>
  </FormDialog>;
}

function ResultDialog({ detail, action, onDone, onClose }: {
  detail: StudentProjectDetail;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [result, setResult] = useState<'' | ProjectResult>('');
  const [file, setFile] = useState<File | null>(null);
  const { form, problems, check } = useFormProblems(checkProjectResult(result, file));
  const releaseChanges = useUnsavedForm({ result, file: file?.name ?? '' });
  const [sent, setSent] = useState(false);

  function submit() {
    if (!check() || (result !== 'PASSED' && result !== 'FAILED') || !file) return;
    setSent(true);
    void action.run({
      path: `/student-projects/${detail.id}/result`,
      method: 'POST',
      body: projectResultBody(result, file, detail.version),
      success: 'Đã ghi kết quả nghiệm thu đề tài.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  return <FormDialog
    heading="Ghi kết quả"
    confirmLabel={action.busy ? 'Đang lưu…' : 'Lưu kết quả'}
    busy={action.busy}
    error={sent ? action.error : ''}
    formRef={form}
    onSubmit={submit}
    onClose={onClose}>
    <p className="workspace-notice tone-warning" role="note">Hãy kiểm tra kỹ. Sau khi lưu, muốn sửa kết quả phải nhập lý do.</p>
    <ResultChoices result={result} busy={action.busy} problem={problems.result} onChange={setResult} />
    <label>Biên bản nghiệm thu (PDF)
      <input
        type="file"
        accept="application/pdf,.pdf"
        disabled={action.busy}
        aria-invalid={isWrong(problems.file)}
        onChange={event => setFile(event.target.files?.[0] ?? null)} />
      <FieldProblem text={problems.file} />
    </label>
  </FormDialog>;
}

function ResultChoices({ result, busy, problem, onChange }: {
  result: '' | ProjectResult;
  busy: boolean;
  problem?: string;
  onChange: (result: ProjectResult) => void;
}) {
  return <fieldset className="sr-result-choices">
    <legend>Kết quả nghiệm thu</legend>
    {(['PASSED', 'FAILED'] as const).map(choice => (
      <label className="workspace-check sr-result-choice" key={choice}>
        <input type="radio" name="project-result" checked={result === choice} disabled={busy} onChange={() => onChange(choice)} />
        <span>{studentResearchStateLabels[choice]}</span>
      </label>
    ))}
    <GroupProblem text={problem} />
  </fieldset>;
}

function CorrectionDialog({ detail, recorded, action, onDone, onClose }: {
  detail: StudentProjectDetail;
  recorded: ProjectResult;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [draft, setDraft] = useState<CorrectionDraft>({ result: recorded, reason: '', file: null });
  const { form, problems, check } = useFormProblems(checkCorrection(draft, recorded));
  const releaseChanges = useUnsavedForm({ result: draft.result, reason: draft.reason, file: draft.file?.name ?? '' });
  const [sent, setSent] = useState(false);

  function change(changes: Partial<CorrectionDraft>) {
    setDraft(old => ({ ...old, ...changes }));
  }

  function submit() {
    if (!check()) return;
    setSent(true);
    void action.run({
      path: `/student-projects/${detail.id}/result-correction`,
      method: 'POST',
      body: correctionBody(draft, detail.version),
      success: 'Đã sửa kết quả nghiệm thu.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  return <FormDialog
    heading="Sửa kết quả"
    confirmLabel={action.busy ? 'Đang lưu…' : 'Lưu kết quả đã sửa'}
    busy={action.busy}
    error={sent ? action.error : ''}
    formRef={form}
    onSubmit={submit}
    onClose={onClose}>
    <p>Kết quả cũ, kết quả mới và lý do được lưu vào lịch sử. {detail.supervisor.name} sẽ nhận thông báo.</p>
    <ResultChoices result={draft.result} busy={action.busy} problem={problems.change} onChange={result => change({ result })} />
    <label>Lý do sửa kết quả (bắt buộc)
      <textarea
        rows={3}
        maxLength={500}
        value={draft.reason}
        disabled={action.busy}
        aria-invalid={isWrong(problems.reason)}
        onChange={event => change({ reason: event.target.value })} />
      <FieldProblem text={problems.reason} />
    </label>
    <label>Biên bản mới (PDF), bỏ trống để giữ {detail.minutesFile?.name}
      <input
        type="file"
        accept="application/pdf,.pdf"
        disabled={action.busy}
        aria-invalid={isWrong(problems.file)}
        onChange={event => change({ file: event.target.files?.[0] ?? null })} />
      <FieldProblem text={problems.file} />
    </label>
  </FormDialog>;
}
