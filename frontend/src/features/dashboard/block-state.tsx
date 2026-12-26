import type { ServerData } from '../../shared/server-data';

type Source = Pick<ServerData<unknown>, 'data' | 'error' | 'loading' | 'reload'>;

/** A failed reload keeps the old data, so only a source without data counts. */
export function findFailed(sources: readonly Source[]): Source[] {
  return sources.filter(({ data, error }) => data === null && error !== '');
}

export function isStillLoading({ data, loading }: Source): boolean {
  return data === null && loading;
}

export function BlockErrors({ failed }: { failed: readonly Source[] }) {
  if (failed.length === 0) return null;
  return <div className="workspace-load-error dashboard-inline-error" role="alert">
    <span>{failed[0].error}</span>
    <button className="workspace-button" type="button" onClick={() => failed.forEach(source => source.reload())}>Thử lại</button>
  </div>;
}
