import { useState } from 'react';
import { requestKindLabels } from '../../shared/request-words';
import { roleLabels } from '../../shared/roles';
import { SourceErrors } from '../../shared/ScreenMessages';
import { currentSemester, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StudentPicker } from '../../shared/StudentPicker';
import type { StudentItem } from '../../shared/StudentPicker';
import type { useAction } from '../../shared/use-action';
import { ClassChangeFields } from './ClassChangeFields';
import { ownRequestKinds } from './eoffice-api';
import type { ClassOptions, RequestDetail, RequestKind } from './eoffice-api';
import {
  approverRolesFor,
  emptyRequestDraft,
  findRequestProblem,
  formatAmountDigits,
  readAmountDigits,
  requestDraftOf,
  requestFormBody,
  sessionKeyOf,
} from './request-form';
import type { RequestDraft } from './request-form';

export function RequestForm({ mode, fixedKind, edited, isDepartmentHead, action, onDone, onCancel }: {
  mode: 'create' | 'edit';
  fixedKind?: RequestKind;
  edited?: RequestDetail;
  isDepartmentHead: boolean;
  action: ReturnType<typeof useAction>;
  onDone: (submitted: boolean) => void;
  onCancel: () => void;
}) {
  const [draft, setDraft] = useState<RequestDraft>(() => (
    edited ? requestDraftOf(edited) : emptyRequestDraft(fixedKind)
  ));
  const [file, setFile] = useState<File | null>(null);
  const [removeFile, setRemoveFile] = useState(false);
  const [problem, setProblem] = useState('');
  const [sent, setSent] = useState(false);

  const isClassChange = draft.kind === 'CLASS_CHANGE';
  const semesters = useServerData<Semester[]>(isClassChange ? '/semesters' : null);
  const effectiveSemesterId = draft.semesterId || currentSemester(semesters.data ?? [], todayText())?.id || '';
  const classOptionsPath = isClassChange && effectiveSemesterId
    ? `/requests/class-options?${new URLSearchParams(edited ? { semesterId: effectiveSemesterId, requestId: edited.id } : { semesterId: effectiveSemesterId })}`
    : null;
  const classOptions = useServerData<ClassOptions>(classOptionsPath);

  const canChooseKind = mode === 'create' && !fixedKind;
  const canSubmit = !edited || edited.actions.canSubmit;
  const heading = mode === 'edit'
    ? 'Sửa đơn'
    : fixedKind === 'REFERRAL'
      ? 'Soạn giấy giới thiệu thực tập'
      : 'Tạo đơn';

  function change(changes: Partial<RequestDraft>) {
    setDraft(old => ({ ...old, ...changes }));
    setProblem('');
  }

  function changeKind(nextKind: '' | RequestKind) {
    setDraft(old => ({ ...emptyRequestDraft(nextKind || undefined), title: old.title, content: old.content }));
    setFile(null);
    setSent(false);
    setProblem('');
  }

  function save(submit: boolean) {
    const normalizedDraft: RequestDraft = isClassChange ? { ...draft, semesterId: effectiveSemesterId } : draft;
    const selectedClass = classOptions.data?.classes.find(item => item.classCode === normalizedDraft.classCode) ?? null;
    const selectedSession = selectedClass?.sessions.find(item => sessionKeyOf(item) === normalizedDraft.sessionKey) ?? null;
    const classContext = classOptions.data
      ? { startsOn: classOptions.data.startsOn, endsOn: classOptions.data.endsOn, session: selectedSession }
      : null;

    const nextProblem = findRequestProblem(normalizedDraft, file, classContext);
    setProblem(nextProblem);
    if (nextProblem) return;

    const body = requestFormBody(normalizedDraft, {
      mode,
      submit: canSubmit && submit,
      file,
      removeFile: mode === 'edit' && removeFile,
      version: edited?.version,
    });
    const success = canSubmit && submit
      ? 'Đã gửi đơn để duyệt.'
      : mode === 'create'
        ? 'Đã lưu bản nháp.'
        : 'Đã lưu thay đổi.';

    setSent(true);
    void action.run({
      path: edited ? `/requests/${edited.id}` : '/requests',
      method: edited ? 'PUT' : 'POST',
      body,
      success,
      onSuccess: () => onDone(canSubmit && submit),
    });
  }

  const approverText = draft.kind
    ? (edited && edited.steps.length > 0
      ? edited.steps.map(step => roleLabels[step.role])
      : approverRolesFor(draft.kind, isDepartmentHead).map(role => roleLabels[role])).join(' → ')
    : '';

  return <form className="workspace-panel workspace-form eoffice-form" noValidate onSubmit={event => { event.preventDefault(); save(canSubmit); }}>
    <h2>{heading}</h2>
    {canChooseKind
      ? <label>Loại đơn
        <select value={draft.kind} disabled={action.busy} onChange={event => changeKind(event.target.value as '' | RequestKind)}>
          <option value="">Chọn loại đơn</option>
          {ownRequestKinds.map(kind => <option value={kind} key={kind}>{requestKindLabels[kind]}</option>)}
        </select>
      </label>
      : draft.kind && <p className="request-kind-label">Loại đơn: <strong>{requestKindLabels[draft.kind]}</strong></p>}

    {draft.kind !== '' && <>
      <p className="workspace-hint request-approvers">Trình tự duyệt: <strong>{approverText}</strong></p>

      {(draft.kind === 'LEAVE' || draft.kind === 'TRAVEL') && <div className="workspace-form-grid">
        <label>Từ ngày
          <input type="date" value={draft.startsOn} disabled={action.busy} onChange={event => change({ startsOn: event.target.value })} />
        </label>
        <label>Đến ngày
          <input type="date" value={draft.endsOn} min={draft.startsOn || undefined} disabled={action.busy} onChange={event => change({ endsOn: event.target.value })} />
        </label>
      </div>}

      {draft.kind === 'PURCHASE' && <div className="workspace-form-grid">
        <label>Số tiền đề nghị (đồng)
          <input
            type="text"
            inputMode="numeric"
            maxLength={15}
            value={formatAmountDigits(draft.amount)}
            disabled={action.busy}
            placeholder="Ví dụ: 1.500.000"
            onChange={event => change({ amount: readAmountDigits(event.target.value) })} />
          <span className="workspace-hint">Nhập số nguyên đồng (từ 1 đến 999.999.999.999).</span>
        </label>
      </div>}

      {draft.kind === 'REFERRAL' && <>
        <StudentPicker<StudentItem>
          student={draft.student}
          path={search => `/requests/students?${new URLSearchParams({ search })}`}
          emptyText="Không có sinh viên phù hợp đang học trong Khoa."
          disabled={action.busy}
          onPick={student => change({ student })} />
        <div className="workspace-form-grid">
          <label>Ngày bắt đầu thực tập (không bắt buộc)
            <input type="date" value={draft.startsOn} disabled={action.busy} onChange={event => change({ startsOn: event.target.value })} />
          </label>
          <label>Ngày kết thúc thực tập (không bắt buộc)
            <input type="date" value={draft.endsOn} min={draft.startsOn || undefined} disabled={action.busy} onChange={event => change({ endsOn: event.target.value })} />
          </label>
        </div>
        <p className="workspace-hint">Thời gian thực tập không bắt buộc; nhập cả hai ngày hoặc để trống cả hai.</p>
      </>}

      {draft.kind === 'CLASS_CHANGE' && <>
        <SourceErrors sources={[semesters]} />
        {semesters.data && semesters.data.length === 0
          ? <p className="workspace-notice tone-warning">Chưa nhận được dữ liệu học kỳ từ Phòng Đào tạo.</p>
          : <ClassChangeFields
            draft={draft}
            semesters={semesters.data ?? []}
            semesterId={effectiveSemesterId}
            options={classOptions}
            disabled={action.busy || classOptions.loading}
            onChange={change} />}
      </>}

      <label>Tiêu đề
        <input type="text" maxLength={200} value={draft.title} disabled={action.busy} onChange={event => change({ title: event.target.value })} />
      </label>
      <label>Nội dung
        <textarea rows={4} maxLength={5000} value={draft.content} disabled={action.busy} onChange={event => change({ content: event.target.value })} />
      </label>
      <label>{edited?.fileName && !removeFile ? `Tệp đính kèm mới, bỏ trống để giữ ${edited.fileName}` : 'Tệp đính kèm (PDF, tối đa 20 MB, không bắt buộc)'}
        <input
          key={draft.kind}
          type="file"
          accept="application/pdf,.pdf"
          disabled={action.busy}
          onChange={event => {
            const nextFile = event.target.files?.[0] ?? null;
            setFile(nextFile);
            if (nextFile) setRemoveFile(false);
            setProblem('');
          }} />
      </label>
      {edited?.fileName && !file && <label className="request-remove-file">
        <input type="checkbox" checked={removeFile} disabled={action.busy} onChange={event => setRemoveFile(event.target.checked)} />
        <span>Bỏ tệp đính kèm hiện tại ({edited.fileName})</span>
      </label>}
    </>}

    {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
    {sent && !problem && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}

    <div className="workspace-inline">
      {draft.kind !== '' && (canSubmit ? <>
        <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>Gửi duyệt</button>
        <button className="workspace-button" type="button" disabled={action.busy} onClick={() => save(false)}>Lưu bản nháp</button>
      </> : (
        <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>Lưu thay đổi</button>
      ))}
      <button className="workspace-button" type="button" disabled={action.busy} onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}
