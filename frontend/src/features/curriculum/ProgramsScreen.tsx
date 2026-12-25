import { formatNumber } from '../../shared/format-number';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { describeCohorts } from './curriculum-api';
import type { ProgramSummary } from './curriculum-api';
import { RecordLink } from './CurriculumParts';
import type { OpenView } from './CurriculumParts';

export function ProgramsScreen({ showFaculty, onOpen }: { showFaculty: boolean; onOpen: OpenView }) {
  const programs = useServerData<ProgramSummary[]>('/programs');
  return <>
    <SourceErrors sources={[programs]} />
    {programs.data ? <section className="workspace-panel" aria-label="Danh sách chương trình đào tạo">
      {programs.data.length === 0 ? <p className="workspace-empty">Chưa nhận được chương trình đào tạo từ Phòng Đào tạo.</p>
        : <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng chương trình đào tạo">
          <table className="workspace-table workspace-stack-table">
            <thead><tr>
              <th scope="col">Chương trình</th><th scope="col">Ngành</th>{showFaculty && <th scope="col">Khoa</th>}<th scope="col">Khóa tuyển sinh</th>
              <th scope="col" className="workspace-num">Học phần</th><th scope="col" className="workspace-num">PLO</th>
            </tr></thead>
            <tbody>{programs.data.map(program => <tr key={program.id}>
              <th scope="row"><RecordLink view={{ area: 'programs', id: program.id }} onOpen={onOpen}>{program.name}</RecordLink><span className="record-code">{program.code}</span></th>
              <td data-label="Ngành">{program.majorName}</td>
              {showFaculty && <td data-label="Khoa">{program.facultyName}</td>}
              <td data-label="Khóa tuyển sinh">{describeCohorts(program)}</td>
              <td data-label="Học phần" className="workspace-num">{formatNumber(program.courses)}</td>
              <td data-label="PLO" className="workspace-num">{formatNumber(program.outcomes)}</td>
            </tr>)}</tbody>
          </table>
        </div>}
    </section> : programs.loading && <LoadingPanel />}
  </>;
}
