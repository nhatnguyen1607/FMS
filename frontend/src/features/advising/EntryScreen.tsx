import { useState } from 'react';
import { fileAddress } from '../../shared/api';
import { advisingEntryKindLabels } from './advising-words';
import { Icon } from '../../shared/Icons';
import { nameWithCode } from '../../shared/names';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay, formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { formatFileSize } from '../../shared/pdf-file';
import type { AdvisingEntryDetail } from './advising-api';
import { ClassLink, EntryKindBadge, StudentLink } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';
import { EntryForm } from './EntryForm';

export function EntryScreen({ entryId, onOpen }: {
  entryId: string;
  onOpen: OpenAdvisingView;
}) {
  const detail = useServerData<AdvisingEntryDetail>(`/advising/entries/${entryId}`);
  const action = useAction();
  const [editing, setEditing] = useState(false);

  if (!detail.data) {
    return <>
      <ScreenMessages action={action} sources={[detail]} />
      {detail.loading && <LoadingPanel />}
    </>;
  }

  const data = detail.data;
  const busy = action.busy || detail.loading || detail.error !== '';

  function finishEditing() {
    setEditing(false);
    detail.reload();
  }

  function cancelEditing() {
    setEditing(false);
    if (action.error) detail.reload();
  }

  if (editing) {
    return <>
      <ScreenMessages action={{ notice: action.notice, error: '' }} sources={[detail]} />
      <EntryForm
        key={data.version}
        mode="edit"
        edited={data}
        action={action}
        onDone={finishEditing}
        onCancel={cancelEditing} />
    </>;
  }

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <article className="workspace-panel record-card" aria-label="Chi tiết ghi nhận sổ tay">
      <div className="record-card-head">
        <div className="record-head-title">
          <h2>{advisingEntryKindLabels[data.kind]}, lớp {data.class.code}, {formatDay(data.heldOn)}</h2>
          <EntryKindBadge kind={data.kind} />
          {data.updatedAt && <StatusBadge tone="neutral">Đã sửa · {formatTime(data.updatedAt)}</StatusBadge>}
        </div>
        <dl className="record-facts">
          <div>
            <dt>Lớp</dt>
            <dd><ClassLink id={data.class.id} onOpen={onOpen}>{`Lớp ${data.class.code}`}</ClassLink></dd>
          </div>
          <div><dt>Ngày thực hiện</dt><dd className="workspace-tabular">{formatDay(data.heldOn)}</dd></div>
          {data.student && (
            <div>
              <dt>Sinh viên</dt>
              <dd>
                {data.actions.canSeeResults
                  ? <StudentLink id={data.student.id} onOpen={onOpen}>{nameWithCode(data.student.name, data.student.code)}</StudentLink>
                  : nameWithCode(data.student.name, data.student.code)}
              </dd>
            </div>
          )}
          <div><dt>Người ghi</dt><dd>{data.writtenBy.name}</dd></div>
          <div><dt>Thời gian ghi</dt><dd className="workspace-tabular">{formatTime(data.createdAt)}</dd></div>
          {data.updatedAt && (
            <div><dt>Lần sửa gần nhất</dt><dd className="workspace-tabular">{formatTime(data.updatedAt)}</dd></div>
          )}
          <div>
            <dt>Biên bản PDF</dt>
            <dd>
              {data.file
                ? (
                  <a className="file-link" href={fileAddress(`/advising/entries/${data.id}/file`)}>
                    <Icon name="document" size={17} />
                    {data.file.name} ({formatFileSize(data.file.size)})
                  </a>
                )
                : <span className="workspace-muted">Không có</span>}
            </dd>
          </div>
        </dl>
      </div>

      <div className="record-body">
        <section className="record-section" aria-label="Nội dung ghi nhận">
          <h3>Nội dung</h3>
          <p className="advising-text">{data.content}</p>
        </section>
        <section className="record-section" aria-label="Hướng xử lý">
          <h3>Hướng xử lý</h3>
          {data.followUp
            ? <p className="advising-text">{data.followUp}</p>
            : <p className="workspace-muted">Chưa cập nhật</p>}
        </section>
      </div>
    </article>

    {data.actions.canEdit && (
      <div className="record-steps" role="group" aria-label="Thao tác ghi nhận">
        <button className="workspace-button" type="button" disabled={busy} onClick={() => setEditing(true)}>Sửa</button>
      </div>
    )}

    {data.versions.length > 0 && (
      <section className="workspace-panel" aria-label="Các phiên bản trước">
        <details className="advising-versions">
          <summary>Các phiên bản trước ({data.versions.length})</summary>
          <ul className="advising-version-list">
            {data.versions.map(version => (
              <li className="advising-version-item" key={version.replacedAt}>
                <dl className="advising-version-facts">
                  <div><dt>Thời điểm thay thế</dt><dd className="workspace-tabular">{formatTime(version.replacedAt)}</dd></div>
                  <div><dt>Ngày thực hiện</dt><dd className="workspace-tabular">{formatDay(version.heldOn)}</dd></div>
                  {version.student && (
                    <div><dt>Sinh viên</dt><dd>{nameWithCode(version.student.name, version.student.code)}</dd></div>
                  )}
                  <div><dt>Biên bản PDF</dt><dd>{version.fileName ?? <span className="workspace-muted">Không có</span>}</dd></div>
                </dl>
                <div>
                  <p className="workspace-hint">Nội dung</p>
                  <p className="advising-text">{version.content}</p>
                </div>
                {version.followUp && (
                  <div>
                    <p className="workspace-hint">Hướng xử lý</p>
                    <p className="advising-text">{version.followUp}</p>
                  </div>
                )}
              </li>
            ))}
          </ul>
        </details>
      </section>
    )}
  </>;
}
