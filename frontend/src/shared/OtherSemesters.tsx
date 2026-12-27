import { formatNumber } from './format-number';
import type { Page } from './list-query';
import { useServerData } from './server-data';

/** For a semester without records: `path` is the same list for every semester. Shows nothing when that is empty too. */
export function OtherSemesters({ path, noun, onShow }: { path: string; noun: string; onShow: () => void }) {
  const { data } = useServerData<Page<unknown>>(path);
  if (!data || data.total === 0) return null;
  return <div className="workspace-empty-next">
    <button className="workspace-button" type="button" onClick={onShow}>Xem {formatNumber(data.total)} {noun} ở học kỳ khác</button>
  </div>;
}
