import type { ReactNode } from 'react';
import type { ServerData } from './server-data';

type Sources = ServerData<unknown>[];

export function ScreenMessages({ action, sources }: {
  action: { notice: string; error: string };
  sources: Sources;
}) {
  return <SourceErrors sources={sources}>
    {action.error && <p className="workspace-load-error" role="alert">{action.error}</p>}
    {action.notice && <p className="workspace-success" role="status">{action.notice}</p>}
  </SourceErrors>;
}

/** Says that something could not be loaded and offers to load it again. Other messages go above it. */
export function SourceErrors({ sources, children }: { sources: Sources; children?: ReactNode }) {
  const failed = sources.filter(source => source.error);
  return <div className="workspace-messages">
    {children}
    {failed.length > 0 && <div className="workspace-load-error" role="alert">
      <span>{failed[0].error}</span>
      <button className="workspace-button" type="button" onClick={() => failed.forEach(source => source.reload())}>Thử lại</button>
    </div>}
  </div>;
}

export function LoadingPanel() {
  return <div className="workspace-panel workspace-loading" role="status" aria-busy="true">Đang tải dữ liệu…</div>;
}
