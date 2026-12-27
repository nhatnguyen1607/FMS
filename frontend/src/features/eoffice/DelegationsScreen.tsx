import { useState } from 'react';
import type { FormEvent } from 'react';
import { DateInput } from '../../shared/DateInput';
import { ConfirmDialog } from '../../shared/Dialogs';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { Icon } from '../../shared/Icons';
import { roleLabels } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay, formatTime, todayText } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { portfolioLabels } from '../../shared/session';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import { useAction } from '../../shared/use-action';
import { checkDelegation, emptyDelegationDraft } from './delegation-form';
import { delegationCovers, noViceDeanNotice } from './eoffice-api';
import type { DelegationCover, DelegationItem, DelegationsResponse, ViceDeanCandidate } from './eoffice-api';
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
        ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng ủy quyền">
          <table className="workspace-table workspace-stack-table">
            <thead><tr>
              <th scope="col">{roleLabels.ViceDean}</th>
              <th scope="col">Thời gian</th>
              <th scope="col">Việc được ủy quyền</th>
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
              <td data-label="Việc được ủy quyền">{delegationCovers[item.covers]}</td>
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
            ? 'Chưa có lượt ủy quyền nào. Chọn Ủy quyền để giao việc duyệt cho Phó Trưởng khoa khi bạn vắng.'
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
      <p>Kết thúc ủy quyền của <strong>{ending.viceDean.name}</strong> ({formatDay(ending.startsOn)} – {formatDay(ending.endsOn)}) ngay bây giờ?</p>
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
  const { form, problems, check } = useFormProblems(checkDelegation(draft, today));
  const releaseChanges = useUnsavedForm(draft);
  const [sent, setSent] = useState(false);

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!check()) return;
    setSent(true);
    void action.run({
      path: '/delegations',
      method: 'POST',
      body: {
        viceDeanId: draft.viceDeanId,
        startsOn: draft.startsOn,
        endsOn: draft.endsOn,
        covers: draft.covers,
      },
      success: 'Đã tạo ủy quyền.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  return <form className="workspace-panel workspace-form eoffice-form" ref={form} noValidate onSubmit={submit}>
    <h2>Ủy quyền cho Phó Trưởng khoa</h2>
    <div className="workspace-form-grid">
      <label>{roleLabels.ViceDean}
        <select
          value={draft.viceDeanId}
          aria-invalid={isWrong(problems.viceDeanId)}
          disabled={action.busy}
          onChange={event => setDraft(old => ({ ...old, viceDeanId: event.target.value }))}>
          <option value="">Chọn {roleLabels.ViceDean}</option>
          {candidates.map(candidate => (
            <option value={candidate.id} key={candidate.id}>
              {candidate.name}{candidate.portfolio ? ` · ${portfolioLabels[candidate.portfolio]}` : ''}
            </option>
          ))}
        </select>
        <FieldProblem text={problems.viceDeanId} />
      </label>
      <label>Việc được ủy quyền
        <select
          value={draft.covers}
          disabled={action.busy}
          onChange={event => setDraft(old => ({ ...old, covers: event.target.value as DelegationCover }))}>
          {Object.entries(delegationCovers).map(([id, label]) => <option value={id} key={id}>{label}</option>)}
        </select>
      </label>
      <label>Từ ngày
        <DateInput
          min={today}
          value={draft.startsOn}
          disabled={action.busy}
          problem={problems.startsOn}
          onChange={day => setDraft(old => ({ ...old, startsOn: day }))} />
      </label>
      <label>Đến ngày
        <DateInput
          min={draft.startsOn || today}
          value={draft.endsOn}
          disabled={action.busy}
          problem={problems.endsOn}
          onChange={day => setDraft(old => ({ ...old, endsOn: day }))} />
      </label>
    </div>
    {draft.covers === 'ALL' && <p className="workspace-hint">
      Trong thời gian này, Phó Trưởng khoa chọn được vai trò Trưởng khoa ở đầu trang để duyệt phân công, hội đồng, đề cương, nghiên cứu, hệ số và đơn từ.
      Riêng ủy quyền và chốt năm học vẫn chỉ bạn làm được.
    </p>}
    {sent && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>Ủy quyền</button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
    </div>
  </form>;
}
