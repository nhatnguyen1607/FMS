import { useState } from 'react';
import type { FormEvent } from 'react';
import { api, appRequest } from '../../shared/api';
import type { useAction } from '../../shared/use-action';
import { declarationBody, emptyDeclaration, findDeclarationProblem } from './declaration-form';
import { DeclarationFields } from './DeclarationFields';
import { MatchList } from './MatchList';
import type { AuthorRole, OutputMatch } from './research-api';
import type { OpenView } from './ResearchParts';

/** Looks for the same work first. When a colleague has declared it, the person joins that output instead of declaring it again. */
export function DeclareForm({ years, initialYear, action, onDone, onCancel, onOpen }: {
  years: readonly number[]; initialYear: string; action: ReturnType<typeof useAction>; onDone: () => void; onCancel: () => void; onOpen: OpenView;
}) {
  const [declaration, setDeclaration] = useState(() => emptyDeclaration(initialYear));
  const [file, setFile] = useState<File | null>(null);
  const [problem, setProblem] = useState('');
  const [checking, setChecking] = useState(false);
  const [matches, setMatches] = useState<OutputMatch[]>([]);
  const busy = checking || action.busy;

  async function submit(event: FormEvent) {
    event.preventDefault();
    const next = findDeclarationProblem(declaration, file, false);
    setProblem(next);
    if (next) return;
    setChecking(true);
    try {
      const { academicYear, title, doiOrCode } = declaration;
      const found = await appRequest<OutputMatch[]>(`${api}/research-outputs/matches?${new URLSearchParams({ academicYear, title, doiOrCode })}`, 'GET');
      setMatches(found);
      if (found.length > 0) return;
    } catch (reason) {
      return setProblem(reason instanceof Error ? reason.message : 'Không thể kiểm tra công trình trùng.');
    } finally { setChecking(false); }
    await action.run({
      path: '/research-outputs', method: 'POST', body: declarationBody(declaration, file),
      success: 'Đã kê khai công trình. Giáo vụ Khoa sẽ kiểm tra minh chứng.', onSuccess: onDone,
    });
  }

  function join(match: OutputMatch, role: AuthorRole) {
    void action.run({
      path: `/research-outputs/${match.id}/join`, method: 'POST', body: { role },
      success: `Đã liên kết bạn vào công trình ${match.declaredBy} kê khai.`, onSuccess: onDone,
    });
  }

  return <form className="workspace-panel workspace-form research-form" noValidate onSubmit={event => void submit(event)}>
    <h2>Kê khai công trình</h2>
    <DeclarationFields declaration={declaration} years={years} fileLabel="Minh chứng, tệp PDF tối đa 20 MB"
      onChange={next => { setDeclaration(next); setMatches([]); setProblem(''); }} onFile={next => { setFile(next); setProblem(''); }} />
    {matches.length > 0 && <MatchList matches={matches} initialRole={declaration.role || 'CO_AUTHOR'} busy={busy} onJoin={join} onOpen={onOpen} />}
    {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy || matches.length > 0}>{action.busy ? 'Đang gửi…' : 'Gửi kê khai'}</button>
      <button className="workspace-button" type="button" onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}
