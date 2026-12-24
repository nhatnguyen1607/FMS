import { useEffect, useRef, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { formatNumber } from '../../../shared/format-number';
import { roleLabels } from '../../../shared/roles';
import { formatAssignmentScope } from '../auth-api';
import type { Assignment, Session } from '../auth-api';
import type { Account, AccountPage, Department, Faculty } from './administration-api';
import { GrantForm } from './GrantForm';
import type { buildGrantRequest } from './grant-request';
import { PeopleFilters } from './PeopleFilters';
import { PeoplePager } from './PeoplePager';
import { PeopleTable } from './PeopleTable';
import { changeFilters, countPages, dropDeletedPlaces, emptyPeopleQuery, hasActiveFilters, peoplePath } from './people-query';
import type { PeopleFilterValues, PeopleQuery } from './people-query';
import { LoadingPanel, ScreenMessages } from './ScreenMessages';
import { useServerData } from './server-data';
import { useAction } from './use-action';

const typingDelay = 300;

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
  const [searchText, setSearchText] = useState(query.search);
  const [grantUserId, setGrantUserId] = useState<string | null>(null);
  const list = useRef<HTMLElement>(null);

  useEffect(() => {
    if (searchText === query.search) return;
    const timer = setTimeout(() => {
      setGrantUserId(null);
      onQueryChange(current => changeFilters(current, { search: searchText }));
    }, typingDelay);
    return () => clearTimeout(timer);
  }, [searchText, query.search, onQueryChange]);

  const knownFaculties = faculties.data;
  const knownDepartments = departments.data;
  useEffect(() => {
    if (knownFaculties && knownDepartments) onQueryChange(current => dropDeletedPlaces(current, knownFaculties, knownDepartments));
  }, [knownFaculties, knownDepartments, onQueryChange]);

  const lastPage = people.data ? countPages(people.data.total) : query.page;
  const isPastLastPage = !people.loading && query.page > lastPage;
  useEffect(() => {
    if (isPastLastPage) onQueryChange(current => ({ ...current, page: lastPage }));
  }, [isPastLastPage, lastPage, onQueryChange]);

  const sources = [faculties, departments, people];
  const waiting = sources.some(source => source.loading && !source.data);
  const busy = action.busy || people.loading;
  const filterActive = hasActiveFilters(query);
  const grantTarget = people.data?.items.find(account => account.id === grantUserId) ?? null;

  // The grant form belongs to a person in the list, so another list closes it.
  function showOtherPeople(next: SetStateAction<PeopleQuery>) {
    setGrantUserId(null);
    onQueryChange(next);
  }

  function updateFilters(changes: Partial<PeopleFilterValues>) {
    showOtherPeople(current => changeFilters(current, changes));
  }

  function clearFilters() {
    setSearchText('');
    showOtherPeople(emptyPeopleQuery);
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
    const description = `${roleLabels[assignment.role]} của ${account.name} tại ${formatAssignmentScope(assignment)}`;
    if (!window.confirm(`Thu hồi quyền ${description}?`)) return;
    void action.run({
      path: `/assignments/${assignment.id}`,
      method: 'DELETE',
      success: 'Đã thu hồi quyền.',
      onSuccess: () => refreshAfterRightsChange(account),
    });
  }

  function toggleLock(account: Account) {
    const isBlocked = account.status === 'BLOCKED';
    if (!isBlocked && !window.confirm(`Khóa tài khoản của ${account.name}?\n\nNgười này sẽ bị đăng xuất và không đăng nhập được cho đến khi được mở khóa. Các vai trò đã cấp vẫn được giữ.`)) return;
    void action.run({
      path: `/users/${account.id}/status`,
      method: 'PATCH',
      body: { status: isBlocked ? 'ACTIVE' : 'BLOCKED' },
      success: isBlocked ? `Đã mở khóa tài khoản của ${account.name}.` : `Đã khóa tài khoản của ${account.name}.`,
      onSuccess: people.reload,
    });
  }

  return <>
    <ScreenMessages action={action} sources={sources} />
    {faculties.data && departments.data && <>
      <PeopleFilters session={session} faculties={faculties.data} departments={departments.data}
        filters={query} searchText={searchText} onSearchTextChange={setSearchText} onChange={updateFilters}>
        {people.data && <span className="admin-filter-count" role="status">{formatNumber(people.data.total)} người dùng</span>}
        {filterActive && <button className="workspace-button" type="button" onClick={clearFilters}>Xóa bộ lọc</button>}
      </PeopleFilters>
      {grantTarget && <GrantForm key={grantTarget.id} account={grantTarget} session={session}
        faculties={faculties.data} departments={departments.data} busy={busy}
        onSubmit={body => grant(grantTarget, body)} onClose={() => closeGrant(grantTarget)} />}
      {people.data && <section ref={list} tabIndex={-1} className="workspace-panel" aria-label="Danh sách người dùng" aria-busy={people.loading}>
        {people.data.items.length > 0 && <>
          <PeopleTable session={session} accounts={people.data.items} departments={departments.data} busy={busy}
            onGrant={account => setGrantUserId(account.id)} onRevoke={revoke} onToggleLock={toggleLock} />
          <PeoplePager data={people.data} page={query.page} onPageChange={page => showOtherPeople(current => ({ ...current, page }))} />
        </>}
        {people.data.items.length === 0 && (people.data.total > 0
          ? <p className="admin-empty">Đang mở trang cuối của danh sách…</p>
          : <p className="admin-empty">{filterActive
            ? 'Không có người dùng phù hợp với bộ lọc hiện tại. Hãy thử đổi từ khóa hoặc xóa bộ lọc.'
            : 'Chưa có người dùng nào trong phạm vi này.'}</p>)}
      </section>}
    </>}
    {waiting && <LoadingPanel />}
  </>;
}
