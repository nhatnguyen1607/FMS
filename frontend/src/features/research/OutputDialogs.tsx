import { useState } from 'react';
import { ConfirmDialog, FormDialog, ReasonDialog } from '../../shared/Dialogs';
import { useFormProblems } from '../../shared/form-problems';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { academicYears } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { useAction } from '../../shared/use-action';
import { checkDeclaration, declarationBody, declarationOf } from './declaration-form';
import { DeclarationFields, DeclarationProblemsContext } from './DeclarationFields';
import type { OutputActions, OutputDetail } from './research-api';

export type OutputStep = keyof OutputActions;

type Send = (method: 'POST' | 'PUT' | 'DELETE', path: string, body: unknown, success: string) => void;

export function OutputDialog({ step, detail, action, onDone, onClose }: {
  step: OutputStep; detail: OutputDetail; action: ReturnType<typeof useAction>; onDone: () => void; onClose: () => void;
}) {
  // A message from before this dialog was opened does not belong to it.
  const [sent, setSent] = useState(false);
  const send: Send = (method, path, body, success) => {
    setSent(true);
    void action.run({ path: `/research-outputs/${detail.output.id}${path}`, method, body, success, onSuccess: onDone });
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

function EditDialog({ detail, busy, error, send, onClose }: { detail: OutputDetail; busy: boolean; error: string; send: Send; onClose: () => void }) {
  const semesters = useServerData<Semester[]>('/semesters');
  const [declaration, setDeclaration] = useState(() => declarationOf(detail));
  const [file, setFile] = useState<File | null>(null);
  const { form, problems, check } = useFormProblems(checkDeclaration(declaration, file, true));

  function submit() {
    if (check()) send('PUT', '', declarationBody(declaration, file, detail.version), 'Đã lưu và gửi lại để kiểm tra.');
  }

  return <FormDialog heading="Sửa kê khai" confirmLabel={busy ? 'Đang gửi…' : 'Lưu và gửi lại'} busy={busy} error={error} formRef={form} onSubmit={submit} onClose={onClose}>
    <SourceErrors sources={[semesters]} />
    {semesters.data ? <DeclarationProblemsContext value={problems}><DeclarationFields declaration={declaration} years={academicYears(semesters.data)} fileLabel={`Minh chứng mới, bỏ trống để giữ ${detail.fileName}`}
      onChange={setDeclaration} onFile={setFile} /></DeclarationProblemsContext>
      : semesters.loading && <LoadingPanel />}
  </FormDialog>;
}
