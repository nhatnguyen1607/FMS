import { useState } from 'react';
import type { FormEvent } from 'react';
import { ConfirmDialog } from '../../shared/Dialogs';
import { Icon } from '../../shared/Icons';
import { roleLabels } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay, formatTime, todayText } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { portfolioLabels } from '../../shared/session';
import { useAction } from '../../shared/use-action';
import { emptyDelegationDraft, findDelegationProblem } from './delegation-form';
import { noViceDeanNotice } from './eoffice-api';
import type { DelegationItem, DelegationsResponse, ViceDeanCandidate } from './eoffice-api';
import { DelegationStateBadge } from './EOfficeParts';

export function DelegationsScreen() {
  const data = useServerData<DelegationsResponse>('/delegations');
  const action = useAction();
  const [adding, setAdding] = useState(false);
  const [ending, setEnding] = useState<DelegationItem | null>(null);
  const [endSent, setEndSent] = useState(false);

  const visibleAction = adding ? { notice: action.notice, error: '' } : action;
  const candidates = data.data?.candidates ?? [];
  const items = data.data?.items ?? [];

  function finishCreate() {
    setAdding(false);
    data.reload();
  }

  function confirmEnd() {
    if (!ending) return;
    setEndSent(true);
    void action.run({
      path: `/delegations/${ending.id}/end`,
      method: 'POST',
      success: 'Đã kết thúc ủy quyền.',
      onSuccess: () => {
        setEnding(null);
        data.reload();
      },
    });
  }

  function closeEndDialog() {
    setEnding(null);
    if (action.error) data.reload();
  }

  return <>
    <ScreenMessages action={visibleAction} sources={[data]} />
    {data.data && candidates.length === 0 && (
      <p className="workspace-notice tone-warning eoffice-form">{noViceDeanNotice}</p>
    )}
    {data.data && candidates.length > 0 && !adding && (
      <div className="workspace-actions">
        <button className="workspace-button workspace-primary" type="button" onClick={() => setAdding(true)}>
          <Icon name="shield" size={18} />Ủy quyền
        </button>
      </div>
    )}
    {adding && data.data && (
      <DelegationForm
        candidates={candidates}
        action={action}
        onDone={finishCreate}
        onCancel={() => setAdding(false)} />
    )}
    {data.data && <section className="workspace-panel" aria-label="Danh sách ủy quyền" aria-busy={data.loading}>
      {items.length > 0
        ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng ủy quyền duyệt đơn">
          <table className="workspace-table workspace-stack-table">
            <thead><tr>
              <th scope="col">{roleLabels.ViceDean}</th>
              <th scope="col">Thời gian</th>
              <th scope="col">Người ủy quyền</th>
              <th scope="col">Trạng thái</th>
              <th scope="col">Thao tác</th>
            </tr></thead>
            <tbody>{items.map(item => <tr key={item.id}>
              <th scope="row">
                <strong>{item.viceDean.name}</strong>
                {item.viceDean.portfolio && <span className="request-code">{portfolioLabels[item.viceDean.portfolio]}</span>}
              </th>
              <td data-label="Thời gian" className="workspace-tabular">{formatDay(item.startsOn)} – {formatDay(item.endsOn)}</td>
              <td data-label="Người ủy quyền">{item.delegatedBy}</td>
              <td data-label="Trạng thái">
                <div className="badge-list">
                  <DelegationStateBadge state={item.state} />
                  {item.endedAt && <span className="request-code workspace-tabular">Kết thúc {formatTime(item.endedAt)}</span>}
                </div>
              </td>
              <td data-label="Thao tác">
                {item.state !== 'ENDED'
                  ? <button className="workspace-button workspace-danger" type="button" disabled={action.busy || data.loading}
                    aria-label={`Kết thúc ủy quyền của ${item.viceDean.name}`}
                    onClick={() => { setEndSent(false); setEnding(item); }}>Kết thúc</button>
                  : <span className="workspace-muted">—</span>}
              </td>
            </tr>)}</tbody>
          </table>
        </div>
        : <p className="workspace-empty">
          {candidates.length > 0
            ? 'Chưa có lượt ủy quyền nào. Chọn Ủy quyền để giao quyền duyệt đơn cho Phó Trưởng khoa.'
            : 'Chưa có lượt ủy quyền nào.'}
        </p>}
    </section>}
    {!data.data && data.error === '' && <LoadingPanel />}
    {ending && <ConfirmDialog
      heading="Kết thúc ủy quyền"
      confirmLabel="Kết thúc"
      danger
      busy={action.busy}
      error={endSent ? action.error : ''}
      onConfirm={confirmEnd}
      onClose={closeEndDialog}>
      <p>Kết thúc ủy quyền duyệt đơn của <strong>{ending.viceDean.name}</strong> ({formatDay(ending.startsOn)} – {formatDay(ending.endsOn)}) ngay bây giờ?</p>
    </ConfirmDialog>}
  </>;
}

function DelegationForm({ candidates, action, onDone, onCancel }: {
  candidates: readonly ViceDeanCandidate[];
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onCancel: () => void;
}) {
  const today = todayText();
  const [draft, setDraft] = useState(() => emptyDelegationDraft(today));
  const [problem, setProblem] = useState('');
  const [sent, setSent] = useState(false);

  function submit(event: FormEvent) {
    event.preventDefault();
    const nextProblem = findDelegationProblem(draft, today);
    setProblem(nextProblem);
    if (nextProblem) return;
    setSent(true);
    void action.run({
      path: '/delegations',
      method: 'POST',
      body: {
        viceDeanId: draft.viceDeanId,
        startsOn: draft.startsOn,
        endsOn: draft.endsOn,
      },
      success: 'Đã tạo ủy quyền duyệt đơn.',
      onSuccess: onDone,
    });
  }

  return <form className="workspace-panel workspace-form eoffice-form" noValidate onSubmit={submit}>
    <h2>Ủy quyền duyệt đơn</h2>
    <div className="workspace-form-grid">
      <label>{roleLabels.ViceDean}
        <select
          value={draft.viceDeanId}
          disabled={action.busy}
          onChange={event => { setDraft(old => ({ ...old, viceDeanId: event.target.value })); setProblem(''); }}>
          <option value="">Chọn {roleLabels.ViceDean}</option>
          {candidates.map(candidate => (
            <option value={candidate.id} key={candidate.id}>
              {candidate.name}{candidate.portfolio ? ` · ${portfolioLabels[candidate.portfolio]}` : ''}
            </option>
          ))}
        </select>
      </label>
      <label>Từ ngày
        <input
          type="date"
          min={today}
          value={draft.startsOn}
          disabled={action.busy}
          onChange={event => { setDraft(old => ({ ...old, startsOn: event.target.value })); setProblem(''); }} />
      </label>
      <label>Đến ngày
        <input
          type="date"
          min={draft.startsOn || today}
          value={draft.endsOn}
          disabled={action.busy}
          onChange={event => { setDraft(old => ({ ...old, endsOn: event.target.value })); setProblem(''); }} />
      </label>
    </div>
    {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
    {sent && !problem && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>Ủy quyền</button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}
