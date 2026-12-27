import { useState } from 'react';
import type { FormEvent } from 'react';
import { api, appRequest } from '../../shared/api';
import { useFormProblems } from '../../shared/form-problems';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import { UploadProgress } from '../../shared/UploadProgress';
import type { useAction } from '../../shared/use-action';
import { joinRequestedNotice } from './author-requests';
import { checkDeclaration, declarationBody, emptyDeclaration } from './declaration-form';
import { DeclarationFields, DeclarationProblemsContext } from './DeclarationFields';
import { MatchList } from './MatchList';
import type { AuthorRole, OutputMatch } from './research-api';
import type { OpenView } from './ResearchParts';

/** Looks for the same work first. When a colleague has declared it, the person asks to join that output instead of declaring it again. */
export function DeclareForm({ years, initialYear, action, onDone, onCancel, onOpen }: {
  years: readonly number[]; initialYear: string; action: ReturnType<typeof useAction>; onDone: () => void; onCancel: () => void; onOpen: OpenView;
}) {
  const [declaration, setDeclaration] = useState(() => emptyDeclaration(initialYear));
  const [file, setFile] = useState<File | null>(null);
  const [problem, setProblem] = useState('');
  const { form, problems, check } = useFormProblems(checkDeclaration(declaration, file, false));
  const releaseChanges = useUnsavedForm({ declaration, file: file?.name });
  const [checking, setChecking] = useState(false);
  const [matches, setMatches] = useState<OutputMatch[]>([]);
  const busy = checking || action.busy;

  function finish() {
    releaseChanges();
    onDone();
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    setProblem('');
    if (!check()) return;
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
      success: 'Đã kê khai công trình. Giáo vụ Khoa sẽ kiểm tra minh chứng.', onSuccess: finish,
    });
  }

  function join(match: OutputMatch, role: AuthorRole) {
    void action.run({
      path: `/research-outputs/${match.id}/join`, method: 'POST', body: { role },
      success: joinRequestedNotice(match.declaredBy), onSuccess: finish,
    });
  }

  return <DeclarationProblemsContext value={problems}><form className="workspace-panel workspace-form research-form" ref={form} noValidate onSubmit={event => void submit(event)}>
    <h2>Kê khai công trình</h2>
    <DeclarationFields declaration={declaration} years={years} file={file} fileLabel="Minh chứng, tệp PDF"
      onChange={next => { setDeclaration(next); setMatches([]); setProblem(''); }} onFile={next => { setFile(next); setProblem(''); }} />
    {matches.length > 0 && <MatchList matches={matches} initialRole={declaration.role || 'CO_AUTHOR'} busy={busy} onJoin={join} onOpen={onOpen} />}
    {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
    <UploadProgress />
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy || matches.length > 0}>{action.busy ? 'Đang gửi…' : 'Gửi kê khai'}</button>
      <button className="workspace-button" type="button" onClick={cancel}>Hủy</button>
    </div>
  </form></DeclarationProblemsContext>;
}
