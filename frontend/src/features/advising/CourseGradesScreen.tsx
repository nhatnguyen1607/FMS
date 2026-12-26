import { formatNumber } from '../../shared/format-number';
import { nameWithCode } from '../../shared/names';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { semesterName } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { singleStudentGradeNotice } from './advising-api';
import type { CourseGradeDetail } from './advising-api';
import { courseGradesPath } from './advising-query';
import { GradeHistogram, HighFailureBadge } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';

export function CourseGradesScreen({ courseId, semesterId, onOpen }: {
  courseId: string;
  semesterId: string | null;
  onOpen: OpenAdvisingView;
}) {
  const semesters = useServerData<Semester[]>('/semesters');
  const detail = useServerData<CourseGradeDetail>(courseGradesPath(courseId, semesterId));

  // Kept on screen when the course has no result in the chosen semester, so another one can be chosen.
  const semesterChoice = (semesters.data?.length ?? 0) > 0 && (
    <div className="workspace-toolbar" role="group" aria-label="Chọn học kỳ xem phổ điểm">
      <div className="workspace-filters">
        <SemesterFilter
          semesters={semesters.data ?? []}
          value={semesterId ?? detail.data?.semester?.id ?? ''}
          onChange={next => onOpen({ area: 'grades', courseId, semesterId: next || null })} />
      </div>
    </div>
  );

  if (!detail.data) {
    return <>
      <ScreenMessages action={{ notice: '', error: '' }} sources={[semesters, detail]} />
      {semesterChoice}
      {detail.loading && <LoadingPanel />}
    </>;
  }

  const data = detail.data;
  const courseTitle = nameWithCode(data.course.name, data.course.code);

  return <>
    <ScreenMessages action={{ notice: '', error: '' }} sources={[semesters, detail]} />
    <article className="workspace-panel advising-card" aria-label="Thông tin phổ điểm học phần">
      <div className="advising-head">
        <div className="record-head-title">
          <h2>{courseTitle}</h2>
          <HighFailureBadge highFailure={data.highFailure} />
        </div>
        <dl className="record-facts">
          <div><dt>Bộ môn</dt><dd>{data.department.name}</dd></div>
          <div><dt>Học kỳ</dt><dd>{data.semester ? semesterName(data.semester.code) : <span className="workspace-muted">Chưa có</span>}</dd></div>
          <div><dt>Số sinh viên</dt><dd className="workspace-tabular">{formatNumber(data.results)}</dd></div>
          <div>
            <dt>Điểm trung bình</dt>
            <dd className="workspace-tabular">
              {data.average === null ? <span className="workspace-muted">{singleStudentGradeNotice}</span> : formatNumber(data.average)}
            </dd>
          </div>
          <div>
            <dt>Số sinh viên trượt</dt>
            <dd className="workspace-tabular">
              {data.failed === null ? <span className="workspace-muted">{singleStudentGradeNotice}</span> : formatNumber(data.failed)}
            </dd>
          </div>
          <div>
            <dt>Tỷ lệ trượt</dt>
            <dd className="workspace-tabular">
              {data.failedPercent === null
                ? <span className="workspace-muted">{singleStudentGradeNotice}</span>
                : `${formatNumber(data.failedPercent)}%`}
            </dd>
          </div>
        </dl>
      </div>
      {semesterChoice && <div className="advising-section">{semesterChoice}</div>}
    </article>

    <section className="workspace-panel" aria-label="Biểu đồ phổ điểm toàn học phần">
      <div className="workspace-panel-header"><h2>Phổ điểm toàn học phần</h2></div>
      <div className="advising-chart-wrap">
        <GradeHistogram buckets={data.buckets} title={courseTitle} />
      </div>
    </section>

    <section className="workspace-panel" aria-label="Phổ điểm theo lớp học phần">
      <div className="workspace-panel-header">
        <h2>Lớp học phần <span className="workspace-count">{formatNumber(data.sections.length)}</span></h2>
      </div>
      {data.sections.length > 0 ? (
        <ul className="advising-section-list">
          {data.sections.map(section => (
            <li className="advising-section-item" key={section.classCode}>
              <div className="advising-section-head">
                <h3 className="workspace-tabular">Lớp học phần {section.classCode}</h3>
                <div className="advising-section-stats">
                  <span>Sinh viên: <strong className="workspace-tabular">{formatNumber(section.results)}</strong></span>
                  {section.average === null ? (
                    <span className="workspace-muted">{singleStudentGradeNotice}</span>
                  ) : (
                    <>
                      <span>Điểm trung bình: <strong className="workspace-tabular">{formatNumber(section.average)}</strong></span>
                      <span className="advising-inline-badge">
                        <span>Trượt: <strong className="workspace-tabular">{section.failedPercent === null ? '—' : `${formatNumber(section.failedPercent)}%`}</strong></span>
                        <HighFailureBadge highFailure={section.highFailure} />
                      </span>
                    </>
                  )}
                </div>
              </div>
              <GradeHistogram buckets={section.buckets} title={`lớp học phần ${section.classCode}`} compact />
            </li>
          ))}
        </ul>
      ) : <p className="workspace-empty">Chưa có lớp học phần nào có điểm trong học kỳ này.</p>}
    </section>
  </>;
}
