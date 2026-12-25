import { formatNumber, notConfigured } from '../../shared/format-number';
import { ReviewStatusBadge } from '../../shared/ReviewStatus';
import { formatTime } from '../../shared/semesters';
import { councilRoles } from './theses-api';
import type { ThesisCouncil, ThesisDetail } from './theses-api';
import type { ThesisView } from './thesis-address';
import { RecordLink } from './ThesisParts';

export function DefencePanel({ detail: { council, scores, thesis }, onOpen }: { detail: ThesisDetail; onOpen: (view: ThesisView) => void }) {
  return <div className="defence">
    <section className="workspace-panel" aria-label="Hội đồng bảo vệ">
      <div className="workspace-panel-header"><h2>Hội đồng bảo vệ</h2>{council && <ReviewStatusBadge status={council.status} />}</div>
      {council
        ? <CouncilFacts council={council} onOpen={onOpen} />
        : <p className="workspace-empty">{thesis.status === 'FAILED' ? 'Khóa luận đã kết thúc trước khi xếp hội đồng.'
          : thesis.step < 4 ? 'Khóa luận được xếp hội đồng sau khi đạt kiểm tra đạo văn.' : 'Trưởng Bộ môn chưa xếp khóa luận vào hội đồng.'}</p>}
    </section>
    <section className="workspace-panel" aria-label="Điểm khóa luận">
      <div className="workspace-panel-header"><h2>Điểm khóa luận</h2></div>
      <dl className="score-list">
        <Score label="Hướng dẫn" value={scores.supervisor} />
        <Score label="Phản biện" value={scores.reviewer} />
        <Score label="Hội đồng" value={scores.council} />
        <div className="is-final"><dt>Điểm cuối</dt><dd>{scores.final === null ? <span className="workspace-muted">{notConfigured}</span> : formatNumber(scores.final)}</dd></div>
      </dl>
      {scores.final === null && <p className="workspace-hint score-note">Điểm cuối và kết quả đạt chỉ được tính khi Khoa có trọng số điểm và mức điểm đạt đã duyệt.</p>}
    </section>
  </div>;
}

function Score({ label, value }: { label: string; value: number | null }) {
  return <div><dt>{label}</dt><dd>{value === null ? <span className="workspace-muted">Chưa nhập</span> : formatNumber(value)}</dd></div>;
}

function CouncilFacts({ council, onOpen }: { council: ThesisCouncil; onOpen: (view: ThesisView) => void }) {
  return <dl className="council-facts">
    <div><dt>Tên</dt><dd><RecordLink view={{ area: 'councils', id: council.id }} onOpen={onOpen}>{council.name}</RecordLink></dd></div>
    <div><dt>Thời gian</dt><dd>{council.defendsAt ? formatTime(council.defendsAt) : <span className="workspace-muted">Chưa đặt</span>}</dd></div>
    <div><dt>Phòng</dt><dd>{council.room ?? <span className="workspace-muted">Chưa đặt</span>}</dd></div>
    {council.members.map(({ id, name, role }) => <div key={id}><dt>{councilRoles[role]}</dt><dd>{name}</dd></div>)}
  </dl>;
}
