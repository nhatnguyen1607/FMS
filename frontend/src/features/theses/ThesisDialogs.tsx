import { useState } from 'react';
import type { ReactNode } from 'react';
import { ConfirmDialog, FormDialog, ReasonDialog } from '../../shared/Dialogs';
import { FileInput } from '../../shared/FileInput';
import { listProblems, useFormProblems } from '../../shared/form-problems';
import { findPdfProblem } from '../../shared/pdf-file';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import type { ServerData } from '../../shared/server-data';
import { useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import { useVersionConflict } from '../../shared/version-conflict';
import { VersionConflictNotice } from '../../shared/VersionConflictNotice';
import type { LecturerChoices, ThesisDetail } from './theses-api';
import { decimalText, draftBody, readDecimal } from './thesis-forms';
import { LecturerSelect } from './ThesisParts';
import { TitleFields } from './TitleFields';

export type ThesisStep = 'edit' | 'reviewer' | 'outline' | 'draft' | 'plagiarism' | 'scores' | 'fail' | 'undo-fail' | 'cancel';

type Send = (method: 'POST' | 'PUT', path: string, body: unknown, success: string, release?: () => void) => void;
type StepProps = { detail: ThesisDetail; busy: boolean; error: string; conflictNotice: ReactNode; send: Send; onClose: () => void };

export function ThesisDialog({ step, source, detail, action, onDone, onClose }: {
  step: ThesisStep; source: ServerData<ThesisDetail>; detail: ThesisDetail; action: ReturnType<typeof useAction>; onDone: () => void; onClose: () => void;
}) {
  const conflict = useVersionConflict(detail.version, action.error, source);
  const send: Send = (method, path, body, success, release) => {
    conflict.start();
    void action.run({
      path: `/theses/${detail.thesis.id}${path}`, method, body, success,
      onSuccess: () => {
        release?.();
        onDone();
      },
    });
  };
  const conflictNotice = <VersionConflictNotice conflict={conflict} />;
  const props: StepProps = { detail, busy: action.busy || source.loading, error: conflict.refusal, conflictNotice, send, onClose };
  const { studentName } = detail.thesis;

  if (step === 'edit') return <TopicDialog {...props} />;
  if (step === 'reviewer') return <ReviewerDialog {...props} />;
  if (step === 'draft') return <DraftDialog {...props} />;
  if (step === 'plagiarism') return <PlagiarismDialog {...props} />;
  if (step === 'scores') return <ScoresDialog {...props} />;
  if (step === 'outline') return <ConfirmDialog heading="Duyệt đề cương" confirmLabel="Duyệt" busy={props.busy} error={props.error} onClose={onClose}
    onConfirm={() => send('POST', '/outline-approval', { version: detail.version }, 'Đã duyệt đề cương.')}>
    <p>Duyệt đề cương của {studentName}. Sau đó bạn có thể nộp bản thảo.</p>
    {conflictNotice}
  </ConfirmDialog>;
  if (step === 'cancel') return <ReasonDialog heading="Hủy đăng ký khóa luận" label="Lý do hủy" confirmLabel="Hủy đăng ký" danger busy={props.busy} error={props.error} onClose={onClose}
    onConfirm={reason => send('POST', '/cancel', { reason, version: detail.version }, 'Đã hủy đăng ký khóa luận.')}>
    <p>Dùng khi đăng ký nhầm. Khóa luận của {studentName} bị gỡ khỏi danh sách, không tính là không đạt, và sinh viên đăng ký lại được ngay. Lịch sử thao tác vẫn giữ thông tin đã đăng ký.</p>
    {conflictNotice}
  </ReasonDialog>;
  if (step === 'undo-fail') return <ReasonDialog heading="Hoàn tác kết quả không đạt" label="Lý do hoàn tác" confirmLabel="Hoàn tác" busy={props.busy} error={props.error} onClose={onClose}
    onConfirm={reason => send('POST', '/undo-fail', { reason, version: detail.version }, 'Đã hoàn tác. Khóa luận tiếp tục từ mốc đang dừng.')}>
    <p>Khóa luận của {studentName} trở lại trạng thái đang thực hiện và tiếp tục từ mốc đã dừng.</p>
    {conflictNotice}
  </ReasonDialog>;
  return <ReasonDialog heading="Ghi nhận không đạt" label="Lý do không đạt" confirmLabel="Ghi nhận không đạt" danger busy={props.busy} error={props.error} onClose={onClose}
    onConfirm={reason => send('POST', '/fail', { reason, version: detail.version }, 'Đã ghi nhận khóa luận không đạt.')}>
    <p>{studentName} rớt môn khóa luận ở học kỳ này và có thể đăng ký lại từ học kỳ sau. Nếu ghi nhầm, chỉ Trưởng khoa hoàn tác được.</p>
    {conflictNotice}
  </ReasonDialog>;
}

function TopicDialog({ detail: { thesis, titleEn, version, reviewer }, busy, error, conflictNotice, send, onClose }: StepProps) {
  const lecturers = useServerData<LecturerChoices>(`/theses/lecturers?semesterId=${thesis.semesterId}`);
  const [titles, setTitles] = useState({ titleVi: thesis.titleVi, titleEn });
  const [supervisorId, setSupervisorId] = useState(thesis.supervisor.id);
  const [problem, setProblem] = useState('');
  const releaseChanges = useUnsavedForm({ titles, supervisorId });

  function submit() {
    const next = !titles.titleVi.trim() || !titles.titleEn.trim() ? 'Hãy nhập tên đề tài bằng tiếng Việt và tiếng Anh.'
      : supervisorId ? '' : 'Hãy chọn giảng viên hướng dẫn.';
    setProblem(next);
    if (!next) send('PUT', '', { ...titles, supervisorId, version }, 'Đã lưu đề tài.', releaseChanges);
  }

  return <FormDialog heading="Sửa đề tài" confirmLabel="Lưu" busy={busy} error={error} problem={problem} onSubmit={submit} onClose={onClose}>
    {conflictNotice}
    <TitleFields titles={titles} onChange={setTitles} />
    <SourceErrors sources={[lecturers]} />
    {lecturers.data ? <LecturerSelect label="Giảng viên hướng dẫn" choices={lecturers.data} value={supervisorId} exceptId={reviewer?.id} countsLoad onChange={setSupervisorId} />
      : lecturers.loading && <LoadingPanel />}
  </FormDialog>;
}

function ReviewerDialog({ detail: { thesis, reviewer, version }, busy, error, conflictNotice, send, onClose }: StepProps) {
  const lecturers = useServerData<LecturerChoices>(`/theses/lecturers?semesterId=${thesis.semesterId}`);
  const [reviewerId, setReviewerId] = useState(reviewer?.id ?? '');
  const [problem, setProblem] = useState('');
  const releaseChanges = useUnsavedForm(reviewerId);

  function submit() {
    setProblem(reviewerId ? '' : 'Hãy chọn giảng viên phản biện.');
    if (reviewerId) send('PUT', '/reviewer', { reviewerId, version }, 'Đã chọn giảng viên phản biện.', releaseChanges);
  }

  return <FormDialog heading="Chọn giảng viên phản biện" confirmLabel="Lưu" busy={busy} error={error} problem={problem} onSubmit={submit} onClose={onClose}>
    {conflictNotice}
    <p>Phản biện phải khác người hướng dẫn, nên {thesis.supervisor.name} không có trong danh sách.</p>
    <SourceErrors sources={[lecturers]} />
    {lecturers.data ? <LecturerSelect label="Giảng viên phản biện" choices={lecturers.data} value={reviewerId} exceptId={thesis.supervisor.id} onChange={setReviewerId} />
      : lecturers.loading && <LoadingPanel />}
  </FormDialog>;
}

function DraftDialog({ detail: { thesis, milestones, version }, busy, error, conflictNotice, send, onClose }: StepProps) {
  const [file, setFile] = useState<File | null>(null);
  const { form, problems, check } = useFormProblems(listProblems({ file: findPdfProblem(file) }));
  const releaseChanges = useUnsavedForm(file?.name ?? '');

  function submit() {
    if (!check() || !file) return;
    send('PUT', '/draft', draftBody(file, version), 'Đã nộp bản thảo.', releaseChanges);
  }

  return <FormDialog heading="Nộp bản thảo" confirmLabel={busy ? 'Đang tải lên…' : 'Nộp'} busy={busy} error={error} formRef={form} onSubmit={submit} onClose={onClose}>
    {conflictNotice}
    {milestones[1].fileName && <p>Tệp mới thay cho {milestones[1].fileName}.{thesis.plagiarismRate !== null && ' Tỷ lệ trùng lặp đã nhập được xóa để kiểm tra lại.'}</p>}
    <FileInput label="Tệp PDF" file={file} disabled={busy} problem={problems.file} onChange={setFile} />
  </FormDialog>;
}

function PlagiarismDialog({ detail: { thesis, version }, busy, error, conflictNotice, send, onClose }: StepProps) {
  const [text, setText] = useState(decimalText(thesis.plagiarismRate));
  const [problem, setProblem] = useState('');
  const releaseChanges = useUnsavedForm(text);

  function submit() {
    const rate = readDecimal(text, 100);
    setProblem(rate === null ? 'Hãy nhập số từ 0 đến 100, tối đa hai chữ số thập phân.' : '');
    if (rate !== null) send('PUT', '/plagiarism', { rate, version }, 'Đã lưu tỷ lệ trùng lặp.', releaseChanges);
  }

  return <FormDialog heading="Kết quả kiểm tra đạo văn" confirmLabel="Lưu" busy={busy} error={error} problem={problem} onSubmit={submit} onClose={onClose}>
    {conflictNotice}
    <label>Tỷ lệ trùng lặp (%)
      <input type="text" inputMode="decimal" value={text} autoFocus aria-invalid={problem ? true : undefined} onChange={event => { setText(event.target.value); setProblem(''); }} />
    </label>
    <p className="workspace-hint">Trên 20% thì khóa luận không đạt điều kiện bảo vệ và cần nộp bản thảo khác.</p>
  </FormDialog>;
}

const scoreFields = [['supervisor', 'Điểm hướng dẫn'], ['reviewer', 'Điểm phản biện'], ['council', 'Điểm hội đồng']] as const;

function ScoresDialog({ detail: { thesis, scores, version }, busy, error, conflictNotice, send, onClose }: StepProps) {
  const [texts, setTexts] = useState({ supervisor: decimalText(scores.supervisor), reviewer: decimalText(scores.reviewer), council: decimalText(scores.council) });
  const [problem, setProblem] = useState('');
  const releaseChanges = useUnsavedForm(texts);

  function submit() {
    const values = { supervisor: readDecimal(texts.supervisor, 10), reviewer: readDecimal(texts.reviewer, 10), council: readDecimal(texts.council, 10) };
    const isComplete = Object.values(values).every(value => value !== null);
    setProblem(isComplete ? '' : 'Hãy nhập đủ ba điểm từ 0 đến 10, tối đa hai chữ số thập phân.');
    if (isComplete) send('PUT', '/scores', { ...values, version }, 'Đã lưu điểm bảo vệ.', releaseChanges);
  }

  return <FormDialog heading={`Điểm bảo vệ của ${thesis.studentName}`} confirmLabel="Lưu điểm" busy={busy} error={error} problem={problem} onSubmit={submit} onClose={onClose}>
    {conflictNotice}
    <div className="score-fields">
      {scoreFields.map(([name, label], index) => <label key={name}>{label}
        <input type="text" inputMode="decimal" value={texts[name]} autoFocus={index === 0} onChange={event => { setTexts({ ...texts, [name]: event.target.value }); setProblem(''); }} />
      </label>)}
    </div>
    <p className="workspace-hint">Mỗi lần sửa điểm đều được ghi vào lịch sử cùng điểm cũ.</p>
  </FormDialog>;
}
