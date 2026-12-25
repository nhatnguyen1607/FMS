import { useState } from 'react';
import { authorRoles, categories } from './research-api';
import type { AuthorRole, OutputMatch } from './research-api';
import { OutputLink, OutputStatusBadge } from './ResearchParts';
import type { OpenView } from './ResearchParts';

export function MatchList({ matches, initialRole, busy, onJoin, onOpen }: {
  matches: readonly OutputMatch[]; initialRole: AuthorRole; busy: boolean; onJoin: (match: OutputMatch, role: AuthorRole) => void; onOpen: OpenView;
}) {
  return <div className="workspace-notice tone-warning research-matches" role="alert">
    <p><strong>Công trình này đã có người kê khai trong năm học.</strong> Mỗi công trình chỉ kê khai một lần. Nếu bạn là tác giả, hãy liên kết vào công trình có sẵn.</p>
    <ul>{matches.map(match => <Match key={match.id} match={match} initialRole={initialRole} busy={busy} onJoin={onJoin} onOpen={onOpen} />)}</ul>
  </div>;
}

function Match({ match, initialRole, busy, onJoin, onOpen }: {
  match: OutputMatch; initialRole: AuthorRole; busy: boolean; onJoin: (match: OutputMatch, role: AuthorRole) => void; onOpen: OpenView;
}) {
  const [role, setRole] = useState<AuthorRole>(match.hasLead ? 'CO_AUTHOR' : initialRole);
  const { content: { title, category, totalAuthors }, declaredBy, linkedAuthors, isOwn, status, hasLead, id } = match;
  const isFull = linkedAuthors >= totalAuthors;

  return <li>
    <p>{isOwn ? <OutputLink id={id} onOpen={onOpen}>{title}</OutputLink> : <strong>{title}</strong>} <OutputStatusBadge status={status} /></p>
    <p>{categories[category]}, {declaredBy} kê khai, đã liên kết {linkedAuthors}/{totalAuthors} tác giả.</p>
    {isOwn && <p>Bạn đã có tên trong công trình này.</p>}
    {!isOwn && status === 'APPROVED' && <p>Công trình đã được duyệt. Trưởng khoa hoặc Phó Trưởng khoa cần trả lại trước khi thêm tác giả.</p>}
    {!isOwn && status !== 'APPROVED' && isFull && <p>Công trình đã đủ số tác giả đã khai. Hãy nhờ {declaredBy} sửa tổng số tác giả.</p>}
    {!isOwn && status !== 'APPROVED' && !isFull && <div className="workspace-inline">
      <label>Vai trò của bạn
        <select value={role} onChange={event => setRole(event.target.value as AuthorRole)}>
          {Object.entries(authorRoles).map(([value, name]) => <option value={value} key={value} disabled={hasLead && value === 'FIRST_CORR'}>{name}</option>)}
        </select>
      </label>
      <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => onJoin(match, role)}>Liên kết vào công trình này</button>
    </div>}
  </li>;
}
