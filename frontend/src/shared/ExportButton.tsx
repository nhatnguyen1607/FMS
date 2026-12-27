import { useEffect, useRef, useState } from 'react';
import { runExport } from './export-file';
import { Icon } from './Icons';

export function ExportButton({ path, fallbackName }: { path: string; fallbackName: string }) {
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState('');
  const request = useRef<AbortController | null>(null);

  useEffect(() => () => request.current?.abort(), []);

  function exportRows() {
    void runExport(request, path, fallbackName, { setExporting, setError });
  }

  return <div className="workspace-export">
    <button className="workspace-button" type="button" disabled={exporting} onClick={exportRows}>
      <Icon name="download" size={18} />{exporting ? 'Đang xuất…' : 'Xuất Excel'}
    </button>
    {error && <p className="workspace-load-error" role="alert">{error}</p>}
  </div>;
}
