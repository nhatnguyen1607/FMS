import { useState } from 'react';
import type { FormEvent } from 'react';
import { FieldProblem, GroupProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import { UploadProgress } from '../../shared/UploadProgress';
import type { useAction } from '../../shared/use-action';
import type { CourseDetail, CourseProgram, SyllabusVersion } from './curriculum-api';
import { OutcomeList } from './CurriculumParts';
import { checkDraft, draftBody, draftFrom, findDraftFileProblem, listOutdated, mostOutcomes, newRow, toggleLink } from './syllabus-form';
import type { OutcomeRow, SyllabusDraft } from './syllabus-form';

/** Writes a new version, which starts as a copy of the source, or corrects the edited one. */
export function SyllabusForm({ course, programs, source, edited, action, onDone, onCancel }: {
  course: CourseDetail['course']; programs: readonly CourseProgram[]; source: SyllabusVersion | undefined; edited: SyllabusVersion | undefined;
  action: ReturnType<typeof useAction>; onDone: () => void; onCancel: () => void;
}) {
  const [draft, setDraft] = useState<SyllabusDraft>(() => draftFrom(source, programs, edited !== undefined));
  const [file, setFile] = useState<File | null>(null);
  const [fileProblem, setProblem] = useState('');
  const versionNo = edited?.versionNo ?? (source?.versionNo ?? 0) + 1;
  const { form, problems, check } = useFormProblems(checkDraft(draft, versionNo));
  const releaseChanges = useUnsavedForm({ draft, file: file?.name });
  const offered = programs.map(program => ({ ...program, outcomes: program.outcomes.filter(outcome => outcome.isCurrent) })).filter(program => program.outcomes.length > 0);
  const dropped = source ? listOutdated(source, programs) : [];

  const change = (next: Partial<SyllabusDraft>) => setDraft(old => ({ ...old, ...next }));

  const changeRow = (changed: OutcomeRow) => change({ rows: draft.rows.map(row => row.key === changed.key ? changed : row) });

  function submit(event: FormEvent) {
    event.preventDefault();
    const wrongFile = findDraftFileProblem(file, edited !== undefined);
    setProblem(wrongFile);
    if (!check() || wrongFile) return;
    void action.run({
      path: edited ? `/syllabuses/${edited.id}` : `/syllabuses/courses/${course.id}`, method: edited ? 'PUT' : 'POST',
      body: draftBody(draft, file, edited?.version), success: 'Đã lưu đề cương. Hãy gửi duyệt khi đã soạn xong.', onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  return <form className="workspace-panel workspace-form" ref={form} noValidate onSubmit={submit}>
    <h2>{edited ? `Sửa phiên bản ${versionNo}` : versionNo === 1 ? 'Tạo đề cương' : `Tạo phiên bản ${versionNo}`}</h2>
    <label>{edited ? `Tệp đề cương mới, bỏ trống để giữ ${edited.fileName}` : 'Tệp đề cương, PDF tối đa 20 MB'}
      <input type="file" accept="application/pdf,.pdf" onChange={event => { setFile(event.target.files?.[0] ?? null); setProblem(''); }} />
    </label>
    <GroupProblem text={fileProblem} />
    {versionNo > 1 && <label>Nội dung thay đổi so với phiên bản trước
      <textarea rows={3} maxLength={1000} value={draft.changeNote} aria-invalid={isWrong(problems.changeNote)} onChange={event => change({ changeNote: event.target.value })} />
      <FieldProblem text={problems.changeNote} />
    </label>}
    {dropped.length > 0 && <p className="workspace-notice tone-warning">Các PLO sau đã đổi hoặc không còn áp dụng nên được bỏ khỏi ma trận: {dropped.join('; ')}. Hãy chọn lại.</p>}
    {offered.length === 0 && <p className="workspace-notice tone-warning">Chưa có PLO nào áp dụng cho học phần này, nên chưa lập được ma trận. Bạn vẫn có thể nhập CLO.</p>}
    {offered.length > 0 && <div>{offered.map(program => <details className="program-outcomes" key={program.id}>
      <summary>Nội dung PLO của {program.name}</summary>
      <OutcomeList outcomes={program.outcomes} />
    </details>)}</div>}
    {draft.rows.map(row => <OutcomeFields key={row.key} row={row} programs={offered} problems={problems} onChange={changeRow}
      onRemove={() => change({ rows: draft.rows.filter(other => other.key !== row.key) })} />)}
    <div className="workspace-inline">
      <button className="workspace-button" type="button" disabled={draft.rows.length >= mostOutcomes} onClick={() => change({ rows: [...draft.rows, newRow(draft.rows)] })}>Thêm CLO</button>
    </div>
    <UploadProgress />
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>{action.busy ? 'Đang lưu…' : 'Lưu bản nháp'}</button>
      <button className="workspace-button" type="button" onClick={cancel}>Hủy</button>
    </div>
  </form>;
}

function OutcomeFields({ row, programs, problems, onChange, onRemove }: {
  row: OutcomeRow; programs: readonly CourseProgram[]; problems: Problems; onChange: (row: OutcomeRow) => void; onRemove: () => void;
}) {
  return <fieldset className="outcome-fields">
    <legend>{row.code.trim() || 'CLO chưa có mã'}</legend>
    <div className="outcome-text">
      <label>Mã
        <input value={row.code} maxLength={20} aria-invalid={isWrong(problems[`code-${row.key}`])} onChange={event => onChange({ ...row, code: event.target.value })} />
        <FieldProblem text={problems[`code-${row.key}`]} />
      </label>
      <label>Nội dung
        <textarea rows={2} maxLength={1000} value={row.content} aria-invalid={isWrong(problems[`content-${row.key}`])}
          onChange={event => onChange({ ...row, content: event.target.value })} />
        <FieldProblem text={problems[`content-${row.key}`]} />
      </label>
      <button className="workspace-button workspace-quiet" type="button" onClick={onRemove}>Xóa<span className="sr-only"> {row.code}</span></button>
    </div>
    {programs.map(program => <div className="outcome-links" role="group" aria-label={`PLO của ${program.name} mà ${row.code} đáp ứng`} key={program.id}>
      <span>{programs.length > 1 ? `PLO của ${program.name}` : 'PLO đáp ứng'}</span>
      {program.outcomes.map(({ id, code, content }) => <label key={id} title={content}>
        <input type="checkbox" checked={row.links.includes(id)} onChange={() => onChange(toggleLink(row, id))} />{code}
      </label>)}
    </div>)}
  </fieldset>;
}
