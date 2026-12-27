import { useState } from 'react';
import { ConfirmDialog, FormDialog, ReasonDialog } from '../../shared/Dialogs';
import { useFormProblems } from '../../shared/form-problems';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { academicYears } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import { describeAuthorDecision } from './author-requests';
import type { AuthorDecision } from './author-requests';
import { checkDeclaration, declarationBody, declarationOf, editFormValues } from './declaration-form';
import { DeclarationFields, DeclarationProblemsContext } from './DeclarationFields';
import type { OutputActions, OutputDetail } from './research-api';

export type OutputStep = Exclude<keyof OutputActions, 'decideAuthors'>;

type Send = (method: 'POST' | 'PUT' | 'DELETE', path: string, body: unknown, success: string, beforeDone?: () => void) => void;

export function OutputDialog({ step, detail, action, onDone, onClose }: {
  step: OutputStep; detail: OutputDetail; action: ReturnType<typeof useAction>; onDone: () => void; onClose: () => void;
}) {
  // A message from before this dialog was opened does not belong to it.
  const [sent, setSent] = useState(false);
  const send: Send = (method, path, body, success, beforeDone) => {
    setSent(true);
    void action.run({
      path: `/research-outputs/${detail.output.id}${path}`,
      method,
      body,
      success,
      onSuccess: () => {
        beforeDone?.();
        onDone();
      },
    });
  };
  const { version } = detail;
  const shared = { busy: action.busy, error: sent ? action.error : '', onClose };

  if (step === 'edit') return <EditDialog detail={detail} send={send} {...shared} />;
  if (step === 'verify') return <ConfirmDialog heading="Xác nhận minh chứng" confirmLabel="Xác nhận" {...shared}
    onConfirm={() => send('POST', '/verify', { version }, 'Đã xác nhận minh chứng.')}>
    <p>Bạn đã đối chiếu tệp minh chứng với thông tin kê khai. Công trình được chuyển cho lãnh đạo Khoa duyệt.</p>
  </ConfirmDialog>;
  if (step === 'approve') return <ConfirmDialog heading="Duyệt công trình" confirmLabel="Duyệt" {...shared}
    onConfirm={() => send('POST', '/approve', { version }, 'Đã duyệt công trình.')}>
    <p>Sau khi duyệt, giờ của công trình được tính vào năm học cho các tác giả đã liên kết.</p>
  </ConfirmDialog>;
  if (step === 'leave') return <ConfirmDialog heading="Rút tên khỏi công trình" confirmLabel="Rút tên" {...shared}
    onConfirm={() => send('DELETE', '/join', undefined, 'Đã rút tên khỏi công trình.')}>
    <p>Bạn sẽ không còn thấy công trình này và không được tính giờ từ công trình.</p>
  </ConfirmDialog>;
  return <ReasonDialog heading="Trả lại để bổ sung" label="Nội dung cần bổ sung" confirmLabel="Trả lại" danger {...shared}
    onConfirm={reason => send('POST', '/return', { reason, version }, 'Đã trả lại công trình.')}>
    <p>{detail.output.declaredBy.name} nhận được nội dung này, sửa kê khai rồi gửi lại để kiểm tra từ đầu.</p>
  </ReasonDialog>;
}

export function AuthorDecisionDialog({ decision, detail, action, reloading, onDone, onFailure, onClose }: {
  decision: AuthorDecision;
  detail: OutputDetail;
  action: ReturnType<typeof useAction>;
  reloading: boolean;
  onDone: () => void;
  onFailure: () => void;
  onClose: () => void;
}) {
  const [sent, setSent] = useState(false);
  const copy = describeAuthorDecision(decision.kind, decision.request, detail.output.status);

  async function confirm() {
    setSent(true);
    let succeeded = false;
    await action.run({
      path: `/research-outputs/${detail.output.id}${copy.endpoint}`,
      method: 'POST',
      body: { version: detail.version },
      success: copy.success,
      onSuccess: () => {
        succeeded = true;
        onDone();
      },
    });
    if (!succeeded) onFailure();
  }

  return <ConfirmDialog heading={copy.heading} confirmLabel={copy.confirmLabel} danger={copy.danger}
    busy={action.busy || reloading} error={sent ? action.error : ''} onConfirm={() => void confirm()} onClose={onClose}>
    <p>{copy.message}</p>
    {copy.recheckNotice && <p className="workspace-notice tone-warning">{copy.recheckNotice}</p>}
  </ConfirmDialog>;
}

function EditDialog({ detail, busy, error, send, onClose }: { detail: OutputDetail; busy: boolean; error: string; send: Send; onClose: () => void }) {
  const semesters = useServerData<Semester[]>('/semesters');
  const [declaration, setDeclaration] = useState(() => declarationOf(detail));
  const [file, setFile] = useState<File | null>(null);
  const { form, problems, check } = useFormProblems(checkDeclaration(declaration, file, true));
  const releaseChanges = useUnsavedForm(editFormValues(declaration, file));

  function submit() {
    if (check()) send('PUT', '', declarationBody(declaration, file, detail.version), 'Đã lưu và gửi lại để kiểm tra.', releaseChanges);
  }

  return <FormDialog heading="Sửa kê khai" confirmLabel={busy ? 'Đang gửi…' : 'Lưu và gửi lại'} busy={busy} error={error} formRef={form} onSubmit={submit} onClose={onClose}>
    <SourceErrors sources={[semesters]} />
    {semesters.data ? <DeclarationProblemsContext value={problems}><DeclarationFields declaration={declaration} years={academicYears(semesters.data)} file={file} fileLabel={`Minh chứng mới, bỏ trống để giữ ${detail.fileName}`}
      onChange={setDeclaration} onFile={setFile} /></DeclarationProblemsContext>
      : semesters.loading && <LoadingPanel />}
  </FormDialog>;
}
