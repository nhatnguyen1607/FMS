import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { advisingAddress } from './advising-address';
import type { AdvisingView } from './advising-address';
import {
  emptyClassesQuery,
  emptyEntriesQuery,
  emptyGradesQuery,
  emptyResultsQuery,
  emptyScholarshipsQuery,
} from './advising-query';
import { ClassesScreen } from './ClassesScreen';
import { ClassScreen } from './ClassScreen';
import { CourseGradesScreen } from './CourseGradesScreen';
import { EntryScreen } from './EntryScreen';
import { GradesScreen } from './GradesScreen';
import { NotebookScreen } from './NotebookScreen';
import { ResultsScreen } from './ResultsScreen';
import { ScholarshipsScreen } from './ScholarshipsScreen';
import { StudentScreen } from './StudentScreen';
import './advising.css';

function describeScreen(view: AdvisingView, facultyName: string | null): { heading: string; subtitle: string } {
  const scope = facultyName ? `thuộc ${facultyName}` : 'trong toàn trường';
  if (view.area === 'student-classes') {
    return view.id === null
      ? { heading: 'Lớp sinh viên', subtitle: `Theo dõi cố vấn, họp lớp và tư vấn học tập ${scope}` }
      : { heading: 'Chi tiết lớp sinh viên', subtitle: 'Cố vấn phụ trách, kết quả học tập và sổ tay của lớp' };
  }
  if (view.area === 'student-results') {
    return view.id === null
      ? { heading: 'Kết quả học tập', subtitle: `Điểm trung bình, tín chỉ đạt và cảnh báo học vụ ${scope}` }
      : { heading: 'Kết quả học tập sinh viên', subtitle: 'Bảng điểm theo học kỳ và nhật ký tư vấn học tập' };
  }
  if (view.area === 'scholarships') {
    return { heading: 'Học bổng', subtitle: `Danh sách sinh viên được xét học bổng ${scope}` };
  }
  if (view.area === 'grades') {
    return view.courseId === null
      ? { heading: 'Phổ điểm', subtitle: `Thống kê điểm và tỷ lệ trượt theo học phần ${scope}` }
      : { heading: 'Phổ điểm học phần', subtitle: 'Phân bố điểm toàn học phần và theo từng lớp học phần' };
  }
  return view.id === null
    ? { heading: 'Sổ tay cố vấn', subtitle: `Biên bản họp lớp và nhật ký tư vấn học tập ${scope}` }
    : { heading: 'Chi tiết ghi nhận sổ tay', subtitle: 'Nội dung, hướng xử lý, biên bản PDF và lịch sử chỉnh sửa' };
}

function listViewOf(view: AdvisingView): AdvisingView | null {
  if (view.area === 'scholarships') return null;
  if (view.area === 'grades') {
    return view.courseId === null ? null : { area: 'grades', courseId: null, semesterId: null };
  }
  return view.id === null ? null : { area: view.area, id: null };
}

export function AdvisingPage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, onOpen }: {
  session: Session;
  view: AdvisingView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  onOpen: (view: AdvisingView) => void;
}) {
  const [classesQuery, setClassesQuery] = useAddressQuery(advisingAddress({ area: 'student-classes', id: null }), emptyClassesQuery);
  const [resultsQuery, setResultsQuery] = useAddressQuery(advisingAddress({ area: 'student-results', id: null }), emptyResultsQuery);
  const [scholarshipsQuery, setScholarshipsQuery] = useAddressQuery(advisingAddress({ area: 'scholarships' }), emptyScholarshipsQuery);
  const [gradesQuery, setGradesQuery] = useAddressQuery(advisingAddress({ area: 'grades', courseId: null, semesterId: null }), emptyGradesQuery);
  const [entriesQuery, setEntriesQuery] = useAddressQuery(advisingAddress({ area: 'advising-notes', id: null }), emptyEntriesQuery);

  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active.facultyName);
  const backView = listViewOf(view);

  return <WorkspaceFrame
    className="advising"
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
        {backView && (
          <AppLink className="workspace-button workspace-back" href={advisingAddress(backView)} onFollow={() => onOpen(backView)}>
            Về danh sách
          </AppLink>
        )}
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'student-classes' && (view.id === null
        ? <ClassesScreen active={active} query={classesQuery} onQueryChange={setClassesQuery} onOpen={onOpen} />
        : <ClassScreen key={view.id} active={active} classId={view.id} initialSemesterId={classesQuery.semesterId} onOpen={onOpen} />)}
      {view.area === 'student-results' && (view.id === null
        ? <ResultsScreen active={active} query={resultsQuery} onQueryChange={setResultsQuery} onOpen={onOpen} />
        : <StudentScreen key={view.id} studentId={view.id} onOpen={onOpen} />)}
      {view.area === 'scholarships' && (
        <ScholarshipsScreen active={active} query={scholarshipsQuery} onQueryChange={setScholarshipsQuery} onOpen={onOpen} />
      )}
      {view.area === 'grades' && (view.courseId === null
        ? <GradesScreen active={active} query={gradesQuery} onQueryChange={setGradesQuery} onOpen={onOpen} />
        : <CourseGradesScreen key={`${view.courseId}:${view.semesterId ?? ''}`} courseId={view.courseId} semesterId={view.semesterId} onOpen={onOpen} />)}
      {view.area === 'advising-notes' && (view.id === null
        ? <NotebookScreen active={active} query={entriesQuery} onQueryChange={setEntriesQuery} onOpen={onOpen} />
        : <EntryScreen key={view.id} entryId={view.id} onOpen={onOpen} />)}
    </main>
  </WorkspaceFrame>;
}
