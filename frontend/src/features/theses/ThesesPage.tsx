import { useCallback, useState } from 'react';
import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { CouncilScreen } from './CouncilScreen';
import { CouncilsScreen } from './CouncilsScreen';
import { emptyCouncilsQuery, emptyThesesQuery } from './theses-query';
import { ThesesScreen } from './ThesesScreen';
import { councilsAddress, thesesAddress, thesisAddress } from './thesis-address';
import type { ThesisView } from './thesis-address';
import { ThesisScreen } from './ThesisScreen';
import './theses.css';

function describeScreen({ area, id }: ThesisView, { role, facultyName, departmentName }: Session['activeAssignment']): { heading: string; subtitle: string } {
  if (area === 'theses' && id !== null) return { heading: 'Chi tiết khóa luận', subtitle: 'Tiến độ bốn mốc, hội đồng và điểm của một sinh viên' };
  if (area === 'councils' && id !== null) return { heading: 'Hội đồng bảo vệ', subtitle: 'Thành viên và các khóa luận của một hội đồng' };
  const place = role === 'DepartmentHead' ? departmentName : facultyName;
  const scope = role === 'Lecturer' ? 'có bạn tham gia' : place ? `của ${place}` : 'trong toàn trường';
  return area === 'theses'
    ? { heading: 'Khóa luận tốt nghiệp', subtitle: `Tiến độ các khóa luận ${scope}` }
    : { heading: 'Hội đồng bảo vệ', subtitle: `Các hội đồng ${scope}` };
}

export function ThesesPage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, onOpen }: {
  session: Session;
  view: ThesisView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  onOpen: (view: ThesisView) => void;
}) {
  // Kept here so the filters are still set after a look at one record.
  const [thesesQuery, setThesesQuery] = useAddressQuery(thesesAddress, emptyThesesQuery);
  const [councilsQuery, setCouncilsQuery] = useAddressQuery(councilsAddress, emptyCouncilsQuery);
  const [listNotice, setListNotice] = useState('');
  const forgetNotice = useCallback(() => setListNotice(''), []);
  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active);
  const list: ThesisView = { area: view.area, id: null };

  function showListAfterCancel(notice: string) {
    setListNotice(notice);
    onOpen({ area: 'theses', id: null });
  }

  return <WorkspaceFrame
    className="theses"
    navigationLabel={navigationLabel}
    navigation={navigation}
    context={<WorkspaceBreadcrumb area={active.facultyName ?? 'Toàn trường'} current={heading} />}
    account={<>
      {accountControls}
      <WorkspaceUser name={session.name} role={roleLabels[active.role]} />
    </>}
    onExit={onExit}
    exitDisabled={exitDisabled}>
    <main className="workspace-main" id="main-content" tabIndex={-1}>
      <div className="workspace-page-heading">
        <div>
          <h1>{heading}</h1>
          <p>{subtitle}</p>
        </div>
        {view.id !== null && <AppLink className="workspace-button workspace-back" href={thesisAddress(list)} onFollow={() => onOpen(list)}>Về danh sách</AppLink>}
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'theses' && (view.id === null
        ? <ThesesScreen initialNotice={listNotice} onNoticeTaken={forgetNotice} active={active} query={thesesQuery} onQueryChange={setThesesQuery} onOpen={onOpen} />
        : <ThesisScreen key={view.id} thesisId={view.id} onOpen={onOpen} onCancelled={showListAfterCancel} />)}
      {view.area === 'councils' && (view.id === null
        ? <CouncilsScreen active={active} query={councilsQuery} onQueryChange={setCouncilsQuery} onOpen={onOpen} />
        : <CouncilScreen key={view.id} councilId={view.id} onOpen={onOpen} />)}
    </main>
  </WorkspaceFrame>;
}
