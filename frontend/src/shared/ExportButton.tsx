import { useEffect, useRef, useState } from 'react';
import { downloadExcel } from './export-file';
import { Icon } from './Icons';

export function ExportButton({ path, fallbackName }: { path: string; fallbackName: string }) {
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState('');
  const request = useRef<AbortController | null>(null);

  useEffect(() => () => request.current?.abort(), []);

  async function exportRows() {
    const controller = new AbortController();
    request.current = controller;
    setExporting(true);
    setError('');
    try {
      await downloadExcel(path, fallbackName, controller.signal);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể xuất tệp Excel. Vui lòng thử lại.');
    } finally {
      setExporting(false);
    }
  }

  return <div className="workspace-export">
    <button className="workspace-button" type="button" disabled={exporting} onClick={() => void exportRows()}>
      <Icon name="download" size={18} />{exporting ? 'Đang xuất…' : 'Xuất Excel'}
    </button>
    {error && <p className="workspace-load-error" role="alert">{error}</p>}
  </div>;
}
