import type { ReactNode } from 'react';
import type { VersionConflict } from './version-conflict';

/** Offers the new state after somebody else saved first. `children` says what was loaded and what stayed. */
export function VersionConflictNotice({ conflict: { view, loading, loadError, reload }, children }: { conflict: VersionConflict; children?: ReactNode }) {
  if (view.kind === 'conflict') return <div className="workspace-notice tone-danger version-conflict" role="alert">
    <p>{view.message}</p>
    {loadError && <p>{loadError}</p>}
    <button className="workspace-button" type="button" disabled={loading} onClick={reload}>{loading ? 'Đang tải…' : 'Tải trạng thái mới'}</button>
  </div>;
  if (view.kind === 'reloaded') return <p className="workspace-notice tone-success" role="status">
    {children ?? 'Đã tải trạng thái mới. Nội dung bạn đã nhập vẫn được giữ nguyên, hãy kiểm tra lại rồi gửi tiếp.'}
  </p>;
  return null;
}
