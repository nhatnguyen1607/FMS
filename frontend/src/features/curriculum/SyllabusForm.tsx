import { useState } from 'react';
import type { FormEvent } from 'react';
import type { useAction } from '../../shared/use-action';
import type { CourseDetail, CourseProgram, SyllabusVersion } from './curriculum-api';
import { OutcomeList } from './CurriculumParts';
import { draftBody, draftFrom, findDraftProblem, listOutdated, mostOutcomes, newRow, toggleLink } from './syllabus-form';
import type { OutcomeRow, SyllabusDraft } from './syllabus-form';

/** Writes a new version, which starts as a copy of the source, or corrects the edited one. */
export function SyllabusForm({ course, programs, source, edited, action, onDone, onCancel }: {
  course: CourseDetail['course']; programs: readonly CourseProgram[]; source: SyllabusVersion | undefined; edited: SyllabusVersion | undefined;
  action: ReturnType<typeof useAction>; onDone: () => void; onCancel: () => void;
}) {
  const [draft, setDraft] = useState<SyllabusDraft>(() => draftFrom(source, programs, edited !== undefined));
  const [file, setFile] = useState<File | null>(null);
  const [problem, setProblem] = useState('');
  const versionNo = edited?.versionNo ?? (source?.versionNo ?? 0) + 1;
  const offered = programs.map(program => ({ ...program, outcomes: program.outcomes.filter(outcome => outcome.isCurrent) })).filter(program => program.outcomes.length > 0);
  const dropped = source ? listOutdated(source, programs) : [];

  function change(next: Partial<SyllabusDraft>) {
    setDraft(old => ({ ...old, ...next }));
    setProblem('');
  }

  const changeRow = (changed: OutcomeRow) => change({ rows: draft.rows.map(row => row.key === changed.key ? changed : row) });

  function submit(event: FormEvent) {
    event.preventDefault();
    const next = findDraftProblem(draft, file, versionNo, edited !== undefined);
    setProblem(next);
    if (next) return;
    void action.run({
      path: edited ? `/syllabuses/${edited.id}` : `/syllabuses/courses/${course.id}`, method: edited ? 'PUT' : 'POST',
      body: draftBody(draft, file, edited?.version), success: 'Đã lưu đề cương. Hãy gửi duyệt khi đã soạn xong.', onSuccess: onDone,
    });
  }

  return <form className="workspace-panel workspace-form" noValidate onSubmit={submit}>
    <h2>{edited ? `Sửa phiên bản ${versionNo}` : versionNo === 1 ? 'Tạo đề cương' : `Tạo phiên bản ${versionNo}`}</h2>
    <label>{edited ? `Tệp đề cương mới, bỏ trống để giữ ${edited.fileName}` : 'Tệp đề cương, PDF tối đa 20 MB'}
      <input type="file" accept="application/pdf,.pdf" onChange={event => { setFile(event.target.files?.[0] ?? null); setProblem(''); }} />
    </label>
    {versionNo > 1 && <label>Nội dung thay đổi so với phiên bản trước
      <textarea rows={3} maxLength={1000} value={draft.changeNote} onChange={event => change({ changeNote: event.target.value })} />
    </label>}
    {dropped.length > 0 && <p className="workspace-notice tone-warning">Các PLO sau đã đổi hoặc không còn áp dụng nên được bỏ khỏi ma trận: {dropped.join('; ')}. Hãy chọn lại.</p>}
    {offered.length === 0 && <p className="workspace-notice tone-warning">Chưa có PLO nào áp dụng cho học phần này, nên chưa lập được ma trận. Bạn vẫn có thể nhập CLO.</p>}
    {offered.length > 0 && <div>{offered.map(program => <details className="program-outcomes" key={program.id}>
      <summary>Nội dung PLO của {program.name}</summary>
      <OutcomeList outcomes={program.outcomes} />
    </details>)}</div>}
    {draft.rows.map(row => <OutcomeFields key={row.key} row={row} programs={offered} onChange={changeRow}
      onRemove={() => change({ rows: draft.rows.filter(other => other.key !== row.key) })} />)}
    <div className="workspace-inline">
      <button className="workspace-button" type="button" disabled={draft.rows.length >= mostOutcomes} onClick={() => change({ rows: [...draft.rows, newRow(draft.rows)] })}>Thêm CLO</button>
    </div>
    {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>{action.busy ? 'Đang lưu…' : 'Lưu bản nháp'}</button>
      <button className="workspace-button" type="button" onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}

function OutcomeFields({ row, programs, onChange, onRemove }: {
  row: OutcomeRow; programs: readonly CourseProgram[]; onChange: (row: OutcomeRow) => void; onRemove: () => void;
}) {
  return <fieldset className="outcome-fields">
    <legend>{row.code.trim() || 'CLO chưa có mã'}</legend>
    <div className="outcome-text">
      <label>Mã<input value={row.code} maxLength={20} onChange={event => onChange({ ...row, code: event.target.value })} /></label>
      <label>Nội dung<textarea rows={2} maxLength={1000} value={row.content} onChange={event => onChange({ ...row, content: event.target.value })} /></label>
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
