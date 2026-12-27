import { useCallback, useState } from 'react';
import type { ReactNode } from 'react';
import { SearchFilter } from './ListFilters';
import { LoadingPanel, SourceErrors } from './ScreenMessages';
import { useServerData } from './server-data';
import { useSearchText } from './use-list-controls';
import './StudentPicker.css';

export type StudentItem = { id: string; code: string; name: string };

export function StudentPicker<T extends StudentItem>({
  student,
  path,
  emptyText,
  disabled = false,
  problem,
  onPick,
  renderSelectedExtra,
  renderOptionExtra,
}: {
  student: T | null;
  path: (search: string) => string;
  emptyText: string;
  disabled?: boolean;
  problem?: string;
  onPick: (student: T | null) => void;
  renderSelectedExtra?: (student: T) => ReactNode;
  renderOptionExtra?: (student: T) => ReactNode;
}) {
  if (student !== null) {
    return <div className="chosen-student">
      <p><strong>{student.name}</strong> <span className="workspace-muted">{student.code}</span>{renderSelectedExtra?.(student)}</p>
      <button className="workspace-button" type="button" disabled={disabled} onClick={() => onPick(null)}>Chọn sinh viên khác</button>
    </div>;
  }
  return <StudentSearch path={path} emptyText={emptyText} disabled={disabled} problem={problem} onPick={onPick} renderOptionExtra={renderOptionExtra} />;
}

function StudentSearch<T extends StudentItem>({
  path,
  emptyText,
  disabled,
  problem,
  onPick,
  renderOptionExtra,
}: {
  path: (search: string) => string;
  emptyText: string;
  disabled: boolean;
  problem: string | undefined;
  onPick: (student: T) => void;
  renderOptionExtra?: (student: T) => ReactNode;
}) {
  const [search, setSearch] = useState('');
  const [text, setText] = useSearchText(search, useCallback((next: string) => setSearch(next), []));
  const students = useServerData<T[]>(path(search));

  return <div className="student-picker">
    <SearchFilter label="Sinh viên" placeholder="Tên hoặc mã sinh viên" value={text} problem={problem} onChange={setText} />
    <SourceErrors sources={[students]} />
    {!students.data && students.loading && <LoadingPanel />}
    {students.data?.length === 0 && <p className="workspace-hint">{emptyText}</p>}
    {students.data && students.data.length > 0 && <ul>
      {students.data.map(item => <li key={item.id}>
        <button type="button" disabled={disabled} onClick={() => onPick(item)}>
          <strong>{item.name}</strong><span>{item.code}</span>{renderOptionExtra?.(item)}
        </button>
      </li>)}
    </ul>}
  </div>;
}
