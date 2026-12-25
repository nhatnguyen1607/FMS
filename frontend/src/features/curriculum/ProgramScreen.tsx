import { formatNumber } from '../../shared/format-number';
import { missingValue } from '../../shared/ProfileParts';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { describeCohorts, groupByBlock } from './curriculum-api';
import type { PlannedCourse, ProgramDetail } from './curriculum-api';
import { OutcomeList } from './CurriculumParts';

export function ProgramScreen({ programId }: { programId: string }) {
  const detail = useServerData<ProgramDetail>(`/programs/${programId}`);
  if (!detail.data) return <><SourceErrors sources={[detail]} />{detail.loading && <LoadingPanel />}</>;
  const { program, courses, outcomes } = detail.data;
  return <>
    <SourceErrors sources={[detail]} />
    <section className="workspace-panel record-head" aria-label="Thông tin chương trình">
      <div className="record-head-title"><h2>{program.name}</h2></div>
      <dl className="record-facts">
        <div><dt>Mã chương trình</dt><dd>{program.code}</dd></div>
        <div><dt>Ngành</dt><dd>{program.majorName}</dd></div>
        <div><dt>Khoa</dt><dd>{program.facultyName}</dd></div>
        <div><dt>Khóa tuyển sinh</dt><dd>{describeCohorts(program)}</dd></div>
      </dl>
    </section>
    <section className="workspace-panel" aria-label="Chuẩn đầu ra của chương trình">
      <div className="workspace-panel-header"><h2>Chuẩn đầu ra (PLO)</h2></div>
      {outcomes.length > 0 ? <OutcomeList outcomes={outcomes} /> : <p className="workspace-empty">Chưa nhận được chuẩn đầu ra từ Phòng Đào tạo.</p>}
    </section>
    <section className="workspace-panel" aria-label="Học phần của chương trình">
      <div className="workspace-panel-header"><h2>Học phần</h2></div>
      {courses.length > 0 ? <CoursesTable courses={courses} /> : <p className="workspace-empty">Chưa nhận được danh sách học phần của chương trình này.</p>}
    </section>
  </>;
}

function CoursesTable({ courses }: { courses: readonly PlannedCourse[] }) {
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng học phần của chương trình">
    <table className="workspace-table workspace-stack-table">
      <thead><tr>
        <th scope="col">Học phần</th><th scope="col">Bộ môn</th><th scope="col" className="workspace-num">Số tín chỉ</th><th scope="col" className="workspace-num">Học kỳ dự kiến</th>
      </tr></thead>
      {groupByBlock(courses).map(group => <tbody key={group.block}>
        <tr className="block-row"><th scope="rowgroup" colSpan={4}>{group.block}</th></tr>
        {group.courses.map(course => <tr key={course.code}>
          <th scope="row">{course.name}<span className="record-code">{course.code}</span></th>
          <td data-label="Bộ môn">{course.departmentName}</td>
          <td data-label="Số tín chỉ" className="workspace-num">{formatNumber(course.credits)}</td>
          <td data-label="Học kỳ dự kiến" className="workspace-num">{course.plannedSemester ?? <span className="workspace-muted">{missingValue}</span>}</td>
        </tr>)}
      </tbody>)}
    </table>
  </div>;
}
