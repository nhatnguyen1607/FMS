import { useId, useState } from 'react';
import type { FormEvent } from 'react';
import { roleLabels, roleOrder } from '../../../shared/roles';
import type { Role } from '../../../shared/roles';
import { useServerData } from '../../../shared/server-data';
import { portfolioLabels } from '../../../shared/session';
import type { Portfolio } from '../../../shared/session';
import { confirmLeaving, useUnsavedForm } from '../../../shared/unsaved-changes';
import type { Account, AccountPage, Department, Faculty } from './administration-api';
import { buildGrantRequest, findHolders, holdersPath, isGrantComplete, ownDepartmentIn } from './grant-request';
import type { GrantChoice } from './grant-request';

export function GrantForm({ account, faculties, departments, busy, onSubmit, onClose }: {
  account: Account;
  faculties: Faculty[];
  departments: Department[];
  busy: boolean;
  onSubmit: (body: ReturnType<typeof buildGrantRequest>) => void;
  onClose: () => void;
}) {
  const [choice, setChoice] = useState<GrantChoice>(() => {
    const facultyId = departments.find(department => department.id === account.departmentId)?.facultyId ?? '';
    return { role: 'Lecturer', facultyId, departmentId: ownDepartmentIn(facultyId, account, departments), portfolio: 'training' };
  });
  useUnsavedForm(choice);
  const { role, facultyId } = choice;
  const people = useServerData<AccountPage>(holdersPath(choice));
  const holders = findHolders(people.data?.items ?? [], account.id, choice);

  function change(changes: Partial<GrantChoice>) {
    setChoice(current => ({ ...current, ...changes }));
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (isGrantComplete(choice)) onSubmit(buildGrantRequest(choice));
  }

  return <form className="workspace-panel workspace-form admin-account-form" onSubmit={submit}>
    <h2>Cấp quyền cho {account.name}</h2>
    <div className="workspace-form-grid">
      <label>Vai trò
        <select autoFocus value={role} onChange={event => change({ role: event.target.value as Role })}>
          {roleOrder.map(id => <option value={id} key={id}>{roleLabels[id]}</option>)}
        </select>
      </label>
      {role !== 'Admin' && <label>Khoa
        <select value={facultyId} required
          onChange={event => change({ facultyId: event.target.value, departmentId: ownDepartmentIn(event.target.value, account, departments) })}>
          <option value="" disabled>Chọn Khoa</option>
          {faculties.map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
        </select>
      </label>}
      {(role === 'DepartmentHead' || role === 'Lecturer') && <DepartmentChoice optional={role === 'Lecturer'} facultyId={facultyId}
        departments={departments.filter(department => department.facultyId === facultyId)}
        emptyLabel={account.departmentId ? 'Giữ nguyên Bộ môn hiện tại' : 'Không chọn'}
        value={choice.departmentId} onChange={departmentId => change({ departmentId })} />}
      {role === 'ViceDean' && <label>Mảng phụ trách
        <select value={choice.portfolio} onChange={event => change({ portfolio: event.target.value as Portfolio })}>
          {Object.entries(portfolioLabels).map(([id, label]) => <option value={id} key={id}>{label}</option>)}
        </select>
      </label>}
    </div>
    {holders.length > 0 && <p className="workspace-notice tone-warning" role="status">
      Vị trí này đang có {holders.join(', ')}. Nếu bạn cấp thêm, tất cả cùng có quyền duyệt. Khi thay người, hãy thu hồi quyền của người cũ trước.
    </p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy || !isGrantComplete(choice)}>Cấp quyền</button>
      <button className="workspace-button" type="button" onClick={() => { if (confirmLeaving()) onClose(); }} disabled={busy}>Đóng</button>
    </div>
  </form>;
}

function DepartmentChoice({ optional, emptyLabel, facultyId, departments, value, onChange }: {
  optional: boolean;
  emptyLabel: string;
  facultyId: string;
  departments: Department[];
  value: string;
  onChange: (departmentId: string) => void;
}) {
  const hintId = useId();
  const isEmpty = departments.length === 0;
  const noChoiceLabel = !facultyId ? 'Chọn Khoa trước' : isEmpty ? 'Khoa này chưa có Bộ môn' : optional ? emptyLabel : 'Chọn Bộ môn';

  return <div className="workspace-field">
    <label>{optional ? 'Bộ môn (không bắt buộc)' : 'Bộ môn'}
      <select value={value} disabled={isEmpty} required={!optional} aria-describedby={optional ? hintId : undefined} onChange={event => onChange(event.target.value)}>
        <option value="" disabled={!optional}>{noChoiceLabel}</option>
        {departments.map(department => <option value={department.id} key={department.id}>{department.name}</option>)}
      </select>
    </label>
    {optional && <p className="workspace-hint" id={hintId}>Bộ môn nơi người này làm việc.</p>}
  </div>;
}
