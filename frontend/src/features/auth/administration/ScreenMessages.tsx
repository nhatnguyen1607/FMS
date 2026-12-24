import type { ServerData } from './server-data';

export function ScreenMessages({ action, sources }: {
  action: { notice: string; error: string };
  sources: ServerData<unknown>[];
}) {
  const failed = sources.filter(source => source.error);
  return <div className="admin-messages">
    {action.error && <p className="workspace-load-error" role="alert">{action.error}</p>}
    {action.notice && <p className="workspace-success" role="status">{action.notice}</p>}
    {failed.length > 0 && <div className="workspace-load-error" role="alert">
      <span>{failed[0].error}</span>
      <button className="workspace-button" type="button" onClick={() => failed.forEach(source => source.reload())}>Thử lại</button>
    </div>}
  </div>;
}

export function LoadingPanel() {
  return <div className="workspace-panel admin-loading" role="status" aria-busy="true">Đang tải dữ liệu…</div>;
}
