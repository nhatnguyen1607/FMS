import { useState } from 'react';
import { DateInput } from '../../shared/DateInput';
import { FieldProblem, GroupProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { requestKindLabels } from '../../shared/request-words';
import { roleLabels } from '../../shared/roles';
import { SourceErrors } from '../../shared/ScreenMessages';
import { currentSemester, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StudentPicker } from '../../shared/StudentPicker';
import type { StudentItem } from '../../shared/StudentPicker';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import { UploadProgress } from '../../shared/UploadProgress';
import type { useAction } from '../../shared/use-action';
import { ClassChangeFields } from './ClassChangeFields';
import { AbsenceNotice } from './AbsenceNotice';
import type { Absence, ClassOptions, RequestDetail, RequestKind } from './eoffice-api';
import {
  approverRolesFor,
  checkRequest,
  emptyRequestDraft,
  formatAmountDigits,
  readAmountDigits,
  requestDraftOf,
  requestFormBody,
  sessionKeyOf,
} from './request-form';
import type { RequestDraft } from './request-form';

export function RequestForm({ mode, fixedKind, kinds = [], edited, copied, skipsDepartment, action, onDone, onCancel }: {
  mode: 'create' | 'edit';
  fixedKind?: RequestKind;
  /** The kinds to choose from when none is fixed. */
  kinds?: readonly RequestKind[];
  edited?: RequestDetail;
  /** A closed request whose text starts a new one. */
  copied?: RequestDetail;
  skipsDepartment: boolean;
  action: ReturnType<typeof useAction>;
  onDone: (submitted: boolean, createdId?: string) => void;
  onCancel: () => void;
}) {
  const [draft, setDraft] = useState<RequestDraft>(() => (
    edited ?? copied ? requestDraftOf((edited ?? copied)!) : emptyRequestDraft(fixedKind)
  ));
  const [file, setFile] = useState<File | null>(null);
  const [removeFile, setRemoveFile] = useState(false);
  const [sent, setSent] = useState(false);

  const isClassChange = draft.kind === 'CLASS_CHANGE';
  const semesters = useServerData<Semester[]>(isClassChange ? '/semesters' : null);
  const effectiveSemesterId = draft.semesterId || currentSemester(semesters.data ?? [], todayText())?.id || '';
  const classOptionsPath = isClassChange && effectiveSemesterId
    ? `/requests/class-options?${new URLSearchParams(edited ? { semesterId: effectiveSemesterId, requestId: edited.id } : { semesterId: effectiveSemesterId })}`
    : null;
  const classOptions = useServerData<ClassOptions>(classOptionsPath);

  const isAbsence = draft.kind === 'LEAVE' || draft.kind === 'TRAVEL';
  const absence = useServerData<Absence>(isAbsence && draft.startsOn && draft.endsOn >= draft.startsOn
    ? `/requests/absence?${new URLSearchParams({ startsOn: draft.startsOn, endsOn: draft.endsOn, ...(edited && { requestId: edited.id }) })}`
    : null);

  const normalizedDraft: RequestDraft = isClassChange ? { ...draft, semesterId: effectiveSemesterId } : draft;
  const selectedClass = classOptions.data?.classes.find(item => item.classCode === draft.classCode) ?? null;
  const classContext = classOptions.data ? {
    startsOn: classOptions.data.startsOn, endsOn: classOptions.data.endsOn,
    session: selectedClass?.sessions.find(item => sessionKeyOf(item) === draft.sessionKey) ?? null,
  } : null;
  const { form, problems, check, reset } = useFormProblems(checkRequest(normalizedDraft, file, classContext));
  const releaseChanges = useUnsavedForm({ draft, file: file?.name, removeFile });

  const canChooseKind = mode === 'create' && !fixedKind && !copied;
  const canSubmit = !edited || edited.actions.canSubmit;
  const heading = mode === 'edit'
    ? 'Sửa đơn'
    : draft.kind === 'REFERRAL'
      ? 'Soạn giấy giới thiệu thực tập'
      : 'Tạo đơn';

  function change(changes: Partial<RequestDraft>) {
    setDraft(old => ({ ...old, ...changes }));
  }

  function changeKind(nextKind: '' | RequestKind) {
    setDraft(old => ({ ...emptyRequestDraft(nextKind || undefined), title: old.title, content: old.content }));
    setFile(null);
    setSent(false);
    reset();
  }

  function save(submit: boolean) {
    if (!check()) return;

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
    void action.run<{ id: string } | undefined>({
      path: edited ? `/requests/${edited.id}` : '/requests',
      method: edited ? 'PUT' : 'POST',
      body,
      success,
      onSuccess: created => {
        releaseChanges();
        onDone(canSubmit && submit, created?.id);
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  const approverText = draft.kind
    ? (edited && edited.steps.length > 0
      ? edited.steps.map(step => roleLabels[step.role])
      : approverRolesFor(draft.kind, skipsDepartment).map(role => roleLabels[role])).join(' → ')
    : '';

  return <form className="workspace-panel workspace-form eoffice-form" ref={form} noValidate onSubmit={event => { event.preventDefault(); save(canSubmit); }}>
    <h2>{heading}</h2>
    {canChooseKind
      ? <label>Loại đơn
        <select value={draft.kind} aria-invalid={isWrong(problems.kind)} disabled={action.busy} onChange={event => changeKind(event.target.value as '' | RequestKind)}>
          <option value="">Chọn loại đơn</option>
          {kinds.map(kind => <option value={kind} key={kind}>{requestKindLabels[kind]}</option>)}
        </select>
        <FieldProblem text={problems.kind} />
      </label>
      : draft.kind && <p className="request-kind-label">Loại đơn: <strong>{requestKindLabels[draft.kind]}</strong></p>}

    {draft.kind !== '' && <>
      <p className="workspace-hint request-approvers">Trình tự duyệt: <strong>{approverText}</strong></p>

      {isAbsence && <div className="workspace-form-grid">
        <label>Từ ngày
          <DateInput value={draft.startsOn} disabled={action.busy} problem={problems.startsOn} onChange={day => change({ startsOn: day })} />
        </label>
        <label>Đến ngày
          <DateInput value={draft.endsOn} min={draft.startsOn || undefined} disabled={action.busy} problem={problems.endsOn} onChange={day => change({ endsOn: day })} />
        </label>
      </div>}

      {isAbsence && absence.data && <AbsenceNotice absence={absence.data} own />}

      {draft.kind === 'PURCHASE' && <div className="workspace-form-grid">
        <label>Số tiền đề nghị (đồng)
          <input
            type="text"
            inputMode="numeric"
            maxLength={15}
            value={formatAmountDigits(draft.amount)}
            disabled={action.busy}
            placeholder="Ví dụ: 1.500.000"
            aria-invalid={isWrong(problems.amount)}
            onChange={event => change({ amount: readAmountDigits(event.target.value) })} />
          <FieldProblem text={problems.amount} />
          <span className="workspace-hint">Nhập số nguyên đồng (từ 1 đến 999.999.999.999).</span>
        </label>
      </div>}

      {draft.kind === 'REFERRAL' && <>
        <StudentPicker<StudentItem>
          student={draft.student}
          path={search => `/requests/students?${new URLSearchParams({ search })}`}
          emptyText="Không có sinh viên phù hợp đang học trong Khoa."
          disabled={action.busy}
          problem={problems.student}
          onPick={student => change({ student })} />
        <div className="workspace-form-grid">
          <label>Ngày bắt đầu thực tập (không bắt buộc)
            <DateInput value={draft.startsOn} disabled={action.busy} problem={problems.startsOn} onChange={day => change({ startsOn: day })} />
          </label>
          <label>Ngày kết thúc thực tập (không bắt buộc)
            <DateInput value={draft.endsOn} min={draft.startsOn || undefined} disabled={action.busy} problem={problems.endsOn} onChange={day => change({ endsOn: day })} />
          </label>
        </div>
        <p className="workspace-hint">Thời gian thực tập không bắt buộc; nhập cả hai ngày hoặc để trống cả hai.</p>
      </>}

      {draft.kind === 'CLASS_CHANGE' && <>
        <SourceErrors sources={[semesters]} />
        {semesters.data && semesters.data.length === 0
          ? <>
            <p className="workspace-notice tone-warning">Chưa nhận được dữ liệu học kỳ từ Phòng Đào tạo.</p>
            <GroupProblem text={problems.semesterId} />
          </>
          : <ClassChangeFields
            draft={draft}
            semesters={semesters.data ?? []}
            semesterId={effectiveSemesterId}
            options={classOptions}
            disabled={action.busy || classOptions.loading}
            problems={problems}
            onChange={change} />}
      </>}

      <label>Tiêu đề
        <input type="text" maxLength={200} value={draft.title} disabled={action.busy} aria-invalid={isWrong(problems.title)} onChange={event => change({ title: event.target.value })} />
        <FieldProblem text={problems.title} />
      </label>
      <label>Nội dung
        <textarea rows={4} maxLength={5000} value={draft.content} disabled={action.busy} aria-invalid={isWrong(problems.content)} onChange={event => change({ content: event.target.value })} />
        <FieldProblem text={problems.content} />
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
          }}
          aria-invalid={isWrong(problems.file)} />
        <FieldProblem text={problems.file} />
      </label>
      {copied?.fileName && !file && <p className="workspace-hint">Tệp của đơn cũ không được chép sang. Hãy chọn lại tệp nếu cần.</p>}
      {edited?.fileName && !file && <label className="workspace-check">
        <input type="checkbox" checked={removeFile} disabled={action.busy} onChange={event => setRemoveFile(event.target.checked)} />
        <span>Bỏ tệp đính kèm hiện tại ({edited.fileName})</span>
      </label>}
    </>}

    {sent && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}

    <UploadProgress />
    <div className="workspace-inline">
      {draft.kind !== '' && (canSubmit ? <>
        <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>Gửi duyệt</button>
        <button className="workspace-button" type="button" disabled={action.busy} onClick={() => save(false)}>Lưu bản nháp</button>
      </> : (
        <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>Lưu thay đổi</button>
      ))}
      <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
    </div>
  </form>;
}
