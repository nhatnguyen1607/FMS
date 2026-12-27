import { useState } from 'react';
import type { FormEvent } from 'react';
import { DateInput } from '../../shared/DateInput';
import { FieldProblem, GroupProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { roleLabels } from '../../shared/roles';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StatusBadge } from '../../shared/StatusBadge';
import { completeTime, shapeTypedTime } from '../../shared/time-input';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import { councilRoles } from './theses-api';
import type { CouncilDetail, CouncilRole, CouncilThesis, LecturerChoices } from './theses-api';
import { checkCouncil, dateTimeValue } from './thesis-forms';
import type { MemberRow } from './thesis-forms';
import { LecturerSelect } from './ThesisParts';

const newCouncilMembers: MemberRow[] = [{ lecturerId: '', role: 'CHAIR' }, { lecturerId: '', role: 'SECRETARY' }, { lecturerId: '', role: 'MEMBER' }];

/** With a council it changes that one, and the semester stays as it is. */
export function CouncilForm({ heading, semesters, initialSemesterId, edited, busy, onSubmit, onCancel }: {
  heading: string; semesters?: Semester[]; initialSemesterId: string; edited?: CouncilDetail; busy: boolean;
  onSubmit: (content: object, semesterId: string) => void; onCancel: () => void;
}) {
  const [semesterId, setSemesterId] = useState(initialSemesterId);
  const [name, setName] = useState(edited?.council.name ?? '');
  const [[day, time], setDefence] = useState(() => dateTimeValue(edited?.council.defendsAt ?? null).split('T').concat('').slice(0, 2));
  const [room, setRoom] = useState(edited?.council.room ?? '');
  const [members, setMembers] = useState<MemberRow[]>(edited ? edited.members.map(({ id, role }) => ({ lecturerId: id, role })) : newCouncilMembers);
  const [thesisIds, setThesisIds] = useState<string[]>(edited?.theses.map(({ id }) => id) ?? []);
  const { form, problems, check } = useFormProblems(checkCouncil({ name, day, time, members }));
  useUnsavedForm({ semesterId, name, day, time, room, members, thesisIds });
  const lecturers = useServerData<LecturerChoices>(`/theses/lecturers?semesterId=${semesterId}`);
  const candidates = useServerData<CouncilThesis[]>(
    `/thesis-councils/candidates?${new URLSearchParams({ semesterId, ...(edited && { councilId: edited.council.id }) })}`);

  function submit(event: FormEvent) {
    event.preventDefault();
    if (check()) onSubmit({
      name: name.trim(), defendsAt: day ? new Date(`${day}T${time}`).toISOString() : null, room: room.trim() || null, members, thesisIds, version: edited?.version,
    }, semesterId);
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  function chooseSemester(id: string) {
    setSemesterId(id);
    setThesisIds([]);
  }

  const toggleThesis = (id: string) => setThesisIds(chosen => chosen.includes(id) ? chosen.filter(other => other !== id) : [...chosen, id]);

  return <form className="workspace-panel workspace-form thesis-form" ref={form} noValidate onSubmit={submit}>
    <h2>{heading}</h2>
    <SourceErrors sources={[lecturers, candidates]} />
    <div className="workspace-form-grid">
      {semesters && <SemesterFilter semesters={semesters} value={semesterId} onChange={chooseSemester} />}
      <label>Tên hội đồng
        <input type="text" value={name} maxLength={150} aria-invalid={isWrong(problems.name)} onChange={event => setName(event.target.value)} />
        <FieldProblem text={problems.name} />
      </label>
      <label>Ngày bảo vệ
        <DateInput value={day} problem={problems.day} onChange={next => setDefence([next, time])} />
      </label>
      <label>Giờ bảo vệ
        <input type="text" inputMode="numeric" autoComplete="off" placeholder="giờ:phút, ví dụ 08:30" value={time}
          aria-invalid={isWrong(problems.time)}
          onChange={event => setDefence([day, shapeTypedTime(event.target.value)])} onBlur={() => setDefence([day, completeTime(time)])} />
        <FieldProblem text={problems.time} />
      </label>
      <label>Phòng
        <input type="text" value={room} maxLength={50} onChange={event => setRoom(event.target.value)} />
      </label>
    </div>
    <div className="council-choices">
      <fieldset>
        <legend>Thành viên</legend>
        {lecturers.data ? <MemberRows members={members} choices={lecturers.data} onChange={setMembers} /> : lecturers.loading && <LoadingPanel />}
        <GroupProblem text={problems.members} />
      </fieldset>
      <fieldset>
        <legend>Khóa luận bảo vệ</legend>
        {!candidates.data && candidates.loading && <LoadingPanel />}
        {candidates.data?.length === 0 && <p className="workspace-hint">Chưa có khóa luận nào của Bộ môn đạt kiểm tra đạo văn mà chưa xếp hội đồng.</p>}
        {candidates.data?.map(thesis => <label className="thesis-choice" key={thesis.id}>
          <input type="checkbox" checked={thesisIds.includes(thesis.id)} onChange={() => toggleThesis(thesis.id)} />
          <span><strong>{thesis.studentName}</strong> <span className="workspace-muted">{thesis.studentCode}</span><span className="thesis-choice-title">{thesis.titleVi}</span></span>
          {thesis.reviewerName === null && <StatusBadge tone="warning">Chưa có phản biện</StatusBadge>}
        </label>)}
      </fieldset>
    </div>
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy}>Lưu hội đồng</button>
      <button className="workspace-button" type="button" onClick={cancel}>Hủy</button>
    </div>
  </form>;
}

function MemberRows({ members, choices, onChange }: { members: MemberRow[]; choices: LecturerChoices; onChange: (members: MemberRow[]) => void }) {
  const replace = (index: number, changes: Partial<MemberRow>) => onChange(members.map((member, position) => position === index ? { ...member, ...changes } : member));
  return <>
    {members.map((member, index) => <div className="member-row" key={index}>
      <label>Vai trò
        <select value={member.role} onChange={event => replace(index, { role: event.target.value as CouncilRole })}>
          {Object.entries(councilRoles).map(([id, label]) => <option value={id} key={id}>{label}</option>)}
        </select>
      </label>
      <LecturerSelect label={roleLabels.Lecturer} choices={choices} value={member.lecturerId} onChange={lecturerId => replace(index, { lecturerId })} />
      <button className="workspace-button workspace-danger" type="button" aria-label={`Bỏ thành viên thứ ${index + 1}`} onClick={() => onChange(members.filter((_, position) => position !== index))}>Bỏ</button>
    </div>)}
    <button className="workspace-button add-member" type="button" onClick={() => onChange([...members, { lecturerId: '', role: 'MEMBER' }])}>Thêm thành viên</button>
  </>;
}
