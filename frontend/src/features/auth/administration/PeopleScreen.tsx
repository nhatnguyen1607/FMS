import { useCallback, useEffect, useRef, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { ConfirmDialog } from '../../../shared/Dialogs';
import { changeFilters, dropDeletedPlaces, hasActiveFilters } from '../../../shared/list-query';
import { Pager } from '../../../shared/Pager';
import { roleLabels } from '../../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../../shared/ScreenMessages';
import { useServerData } from '../../../shared/server-data';
import { formatAssignmentScope } from '../../../shared/session';
import type { Assignment, Session } from '../../../shared/session';
import { confirmLeaving } from '../../../shared/unsaved-changes';
import { useAction } from '../../../shared/use-action';
import { useLastPage, useSearchText } from '../../../shared/use-list-controls';
import type { Account, AccountPage, Department, Faculty } from './administration-api';
import type { buildGrantRequest } from './grant-request';
import { GrantForm } from './GrantForm';
import { emptyPeopleQuery, peoplePath } from './people-query';
import type { PeopleFilterValues, PeopleQuery } from './people-query';
import { PeopleFilters } from './PeopleFilters';
import { PeopleTable } from './PeopleTable';

type ConfirmTarget =
  | { kind: 'revoke'; account: Account; assignment: Assignment }
  | { kind: 'lock'; account: Account };

export function PeopleScreen({ session, query, onQueryChange, onOwnRightsChange }: {
  session: Session;
  query: PeopleQuery;
  onQueryChange: Dispatch<SetStateAction<PeopleQuery>>;
  onOwnRightsChange: () => Promise<void>;
}) {
  const faculties = useServerData<Faculty[]>('/faculties');
  const departments = useServerData<Department[]>('/departments');
  const people = useServerData<AccountPage>(peoplePath(query));
  const action = useAction();
  const [grantUserId, setGrantUserId] = useState<string | null>(null);
  const [confirming, setConfirming] = useState<ConfirmTarget | null>(null);
  const [confirmSent, setConfirmSent] = useState(false);
  const list = useRef<HTMLElement>(null);

  const applySearch = useCallback((search: string) => {
    if (!confirmLeaving()) return false;
    setGrantUserId(null);
    onQueryChange(current => changeFilters(current, { search }));
  }, [onQueryChange]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);

  const showPage = useCallback((page: number) => onQueryChange(current => ({ ...current, page })), [onQueryChange]);
  useLastPage(people, query.page, showPage);

  const knownFaculties = faculties.data;
  const knownDepartments = departments.data;
  useEffect(() => {
    if (knownFaculties && knownDepartments) onQueryChange(current => dropDeletedPlaces(current, knownFaculties, knownDepartments));
  }, [knownFaculties, knownDepartments, onQueryChange]);

  const sources = [faculties, departments, people];
  const waiting = sources.some(source => source.loading && !source.data);
  const busy = action.busy || people.loading;
  const filterActive = hasActiveFilters(query);
  const grantTarget = people.data?.items.find(account => account.id === grantUserId) ?? null;

  // The grant form belongs to a person in the list, so another list closes it.
  function showOtherPeople(next: SetStateAction<PeopleQuery>) {
    if (!confirmLeaving()) return;
    setGrantUserId(null);
    onQueryChange(next);
  }

  function updateFilters(changes: Partial<PeopleFilterValues>) {
    showOtherPeople(current => changeFilters(current, changes));
  }

  function clearFilters() {
    if (!confirmLeaving()) return;
    setSearchText('');
    setGrantUserId(null);
    onQueryChange(emptyPeopleQuery);
  }

  function openGrant(account: Account) {
    if (account.id !== grantUserId && !confirmLeaving()) return;
    setGrantUserId(account.id);
  }

  function closeGrant(account: Account) {
    setGrantUserId(null);
    document.getElementById(`grant-${account.id}`)?.focus();
  }

  function refreshAfterRightsChange(account: Account) {
    people.reload();
    if (account.id === session.id) void onOwnRightsChange();
  }

  function grant(account: Account, body: ReturnType<typeof buildGrantRequest>) {
    void action.run({
      path: `/users/${account.id}/assignments`,
      method: 'POST',
      body,
      success: 'Đã cấp quyền cho người dùng.',
      onSuccess: () => { setGrantUserId(null); list.current?.focus(); refreshAfterRightsChange(account); },
    });
  }

  function revoke(account: Account, assignment: Assignment) {
    setConfirmSent(false);
    setConfirming({ kind: 'revoke', account, assignment });
  }

  function confirmRevoke(account: Account, assignment: Assignment) {
    setConfirmSent(true);
    void action.run({
      path: `/assignments/${assignment.id}`,
      method: 'DELETE',
      success: 'Đã thu hồi quyền.',
      onSuccess: () => { setConfirming(null); refreshAfterRightsChange(account); },
    });
  }

  function toggleLock(account: Account) {
    const isBlocked = account.status === 'BLOCKED';
    if (!isBlocked) {
      setConfirmSent(false);
      setConfirming({ kind: 'lock', account });
      return;
    }
    void action.run({
      path: `/users/${account.id}/status`,
      method: 'PATCH',
      body: { status: 'ACTIVE' },
      success: `Đã mở khóa tài khoản của ${account.name}.`,
      onSuccess: people.reload,
    });
  }

  function confirmLock(account: Account) {
    setConfirmSent(true);
    void action.run({
      path: `/users/${account.id}/status`,
      method: 'PATCH',
      body: { status: 'BLOCKED' },
      success: `Đã khóa tài khoản của ${account.name}.`,
      onSuccess: () => { setConfirming(null); people.reload(); },
    });
  }

  return <>
    <ScreenMessages action={action} sources={sources} />
    {faculties.data && departments.data && <>
      <PeopleFilters session={session} faculties={faculties.data} departments={departments.data}
        query={query} searchText={searchText} total={people.data?.total}
        onSearchTextChange={setSearchText} onChange={updateFilters} onClear={clearFilters} />
      {grantTarget && <GrantForm key={grantTarget.id} account={grantTarget}
        faculties={faculties.data} departments={departments.data} busy={busy}
        onSubmit={body => grant(grantTarget, body)} onClose={() => closeGrant(grantTarget)} />}
      {people.data && <section ref={list} tabIndex={-1} className="workspace-panel" aria-label="Danh sách người dùng" aria-busy={people.loading}>
        {people.data.items.length > 0 && <>
          <PeopleTable session={session} accounts={people.data.items} departments={departments.data} busy={busy}
            onGrant={openGrant} onRevoke={revoke} onToggleLock={toggleLock} />
          <Pager data={people.data} page={query.page} noun="người dùng" onPageChange={page => showOtherPeople(current => ({ ...current, page }))} />
        </>}
        {people.data.items.length === 0 && (people.data.total > 0
          ? <p className="workspace-empty">Đang mở trang cuối của danh sách…</p>
          : <p className="workspace-empty">{filterActive
            ? 'Không có người dùng phù hợp với bộ lọc hiện tại. Hãy thử đổi từ khóa hoặc xóa bộ lọc.'
            : 'Chưa có người dùng nào trong phạm vi này.'}</p>)}
      </section>}
    </>}
    {waiting && <LoadingPanel />}
    {confirming?.kind === 'revoke' && <ConfirmDialog
      heading="Thu hồi quyền"
      confirmLabel="Thu hồi"
      danger
      busy={action.busy}
      error={confirmSent ? action.error : ''}
      onConfirm={() => confirmRevoke(confirming.account, confirming.assignment)}
      onClose={() => setConfirming(null)}>
      <p>Thu hồi quyền {roleLabels[confirming.assignment.role]} của {confirming.account.name} tại {formatAssignmentScope(confirming.assignment)}?</p>
    </ConfirmDialog>}
    {confirming?.kind === 'lock' && <ConfirmDialog
      heading="Khóa tài khoản"
      confirmLabel="Khóa"
      danger
      busy={action.busy}
      error={confirmSent ? action.error : ''}
      onConfirm={() => confirmLock(confirming.account)}
      onClose={() => setConfirming(null)}>
      <p>Khóa tài khoản của {confirming.account.name}?</p>
      <p>Người này sẽ bị đăng xuất và không đăng nhập được cho đến khi được mở khóa. Các vai trò đã cấp vẫn được giữ.</p>
    </ConfirmDialog>}
  </>;
}
