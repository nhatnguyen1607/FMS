import { Icon } from '../../shared/Icons';
import type { CourseOutcome, CourseProgram } from './curriculum-api';

/** Which course outcome supports which outcome of the programmes. On a narrow screen every course outcome lists its codes instead. */
export function OutcomeMatrix({ outcomes, programs }: { outcomes: readonly CourseOutcome[]; programs: readonly CourseProgram[] }) {
  const linked = new Set(outcomes.flatMap(outcome => outcome.links));
  const columns = programs.map(program => ({ ...program, outcomes: program.outcomes.filter(outcome => outcome.isCurrent || linked.has(outcome.id)) }))
    .filter(program => program.outcomes.length > 0);
  const hasGroups = columns.length > 1;
  const groupStart = (index: number) => hasGroups && index === 0 ? 'group-start' : undefined;
  const corner = <th scope="col" rowSpan={hasGroups ? 2 : 1}>Chuẩn đầu ra học phần</th>;

  return <section className="workspace-panel" aria-label="Chuẩn đầu ra học phần và ma trận">
    <div className="workspace-panel-header"><h2>Ma trận CLO – PLO</h2></div>
    {outcomes.length === 0 ? <p className="workspace-empty">Phiên bản này chưa có CLO.</p> : <>
      {columns.length === 0 && <p className="workspace-empty">Chưa có PLO nào áp dụng cho học phần này. Phòng Đào tạo cần gửi chương trình đào tạo có học phần này.</p>}
      <div className="workspace-table-scroll matrix-wide" tabIndex={0} role="region" aria-label="Bảng ma trận CLO – PLO">
        <table className="workspace-table matrix-table">
          <thead>
            {hasGroups && <tr>
              {corner}
              {columns.map(program => <th scope="colgroup" colSpan={program.outcomes.length} className="group-start" key={program.id}>{program.code}</th>)}
            </tr>}
            <tr>
              {!hasGroups && corner}
              {columns.flatMap(program => program.outcomes.map(({ id, code, content, isCurrent }, index) =>
                <th scope="col" key={id} title={content} className={groupStart(index)}>{code}{!isCurrent && <span className="outcome-old">Cũ</span>}</th>))}
            </tr>
          </thead>
          <tbody>{outcomes.map(({ code, content, links }) => <tr key={code}>
            <th scope="row"><strong>{code}</strong><p>{content}</p></th>
            {columns.flatMap(program => program.outcomes.map(({ id }, index) => <td key={id} className={groupStart(index)}>
              {links.includes(id) ? <><Icon name="check" size={18} /><span className="sr-only">Có</span></> : <span className="sr-only">Không</span>}
            </td>))}
          </tr>)}</tbody>
        </table>
      </div>
      <ul className="matrix-narrow">
        {outcomes.map(({ code, content, links }) => <li key={code}>
          <strong>{code}</strong><p>{content}</p>
          {links.length === 0 ? <p className="workspace-muted">Chưa chọn PLO nào.</p> : columns.map(program => {
            const own = program.outcomes.filter(outcome => links.includes(outcome.id));
            return own.length > 0 && <p key={program.id}>Đáp ứng {own.map(outcome => outcome.isCurrent ? outcome.code : `${outcome.code} (cũ)`).join(', ')}
              {hasGroups && <span className="workspace-muted"> của {program.code}</span>}</p>;
          })}
        </li>)}
      </ul>
    </>}
  </section>;
}
