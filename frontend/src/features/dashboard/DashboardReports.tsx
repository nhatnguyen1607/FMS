import { useEffect, useRef, useState } from 'react';
import { Icon } from '../../shared/Icons';
import type { DashboardGateway, DashboardSummary, ReportFormat, ReportJob, ReportSheet } from './dashboard-api';
import { semesterLabels } from './dashboard-format';

function printSheet(sheet: ReportSheet) {
  return <section className="dash-print" aria-label={sheet.title}>
    <h1>{sheet.title}</h1><p>{sheet.subtitle}</p>
    <table><tbody>{sheet.rows.map((row, index) => <tr key={index}>{row.length
      ? row.map((cell, column) => <td key={column}>{cell}</td>)
      : <td colSpan={5}>&nbsp;</td>}</tr>)}</tbody></table>
  </section>;
}

function downloadHref(url: string) {
  try {
    const location = new URL(url, window.location.href);
    return location.origin === window.location.origin ? location.href : null;
  } catch { return null; }
}

export function DashboardReports({ summary, gateway, preview }: { summary: DashboardSummary; gateway: DashboardGateway; preview: boolean }) {
  const [format, setFormat] = useState<ReportFormat>('xlsx');
  const [job, setJob] = useState<ReportJob | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const controller = useRef<AbortController | null>(null);
  const timeout = useRef<number | undefined>(undefined);
  const { filters, scope } = summary;
  const department = summary.departments.find(item => item.id === filters.departmentId);
  const artifact = job?.status === 'ready' ? job.artifact : null;

  useEffect(() => () => {
    controller.current?.abort();
    window.clearTimeout(timeout.current);
  }, []);

  async function generate() {
    controller.current?.abort();
    window.clearTimeout(timeout.current);
    const current = new AbortController();
    controller.current = current;
    const { signal } = current;
    setJob(null);
    setError('');
    setBusy(true);

    function handleFailure(reason: unknown) {
      if (signal.aborted) return;
      setError(reason instanceof Error ? reason.message : 'Không thể tạo báo cáo. Vui lòng thử lại.');
      setBusy(false);
    }

    function receive(report: ReportJob) {
      if (signal.aborted) return;
      setJob(report);
      if (report.status === 'queued' || report.status === 'running') {
        timeout.current = window.setTimeout(() => {
          gateway.getReportJob(report.id, signal).then(receive).catch(handleFailure);
        }, preview ? 400 : 1000);
      } else {
        setBusy(false);
      }
    }

    await gateway.generateReport({ template: 'accreditation', format, filters }, signal).then(receive).catch(handleFailure);
  }

async function downloadSpreadsheet(sheet: ReportSheet, fileName: string) {
    try {
      const { buildWorkbook } = await import('./dashboard-xlsx');
      const url = URL.createObjectURL(buildWorkbook(sheet));
      const link = document.createElement('a');
      link.href = url;
      link.download = fileName;
      link.click();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch {
      setError('Không thể tải tệp Excel. Vui lòng thử lại.');
    }
  }

  const remoteHref = artifact?.kind === 'download' ? downloadHref(artifact.url) : null;
  return <>
    <section className="dash-panel dash-reports" aria-labelledby="report-title">
      <div className="dash-panel-header"><span className="entity-icon"><Icon name="file" size={23} /></span><div><h2 id="report-title">Báo cáo phục vụ kiểm định</h2><p>Tổng hợp chỉ số hoạt động, khối lượng công việc và cảnh báo trong kỳ đã chọn.</p></div></div>
      <form className="dash-report-form" onSubmit={event => { event.preventDefault(); void generate(); }}>
        <dl className="dash-details">
          <div><dt>Phạm vi xuất</dt><dd>{scope.label}{department ? ` · ${department.name}` : ''}</dd></div>
          <div><dt>Kỳ báo cáo</dt><dd>{semesterLabels[filters.semester]} · {filters.academicYear}</dd></div>
        </dl>
        <label>Định dạng<select value={format} disabled={busy} onChange={event => { setFormat(event.target.value as ReportFormat); setJob(null); setError(''); }}>
          <option value="xlsx">Excel (.xlsx)</option><option value="pdf">PDF</option>
        </select></label>
        {format === 'pdf' && <p className="dash-report-help">Chọn “Lưu dưới dạng PDF” trong hộp thoại in của trình duyệt.</p>}
        <button className="dash-button dash-primary" type="submit" disabled={busy}><Icon name="file" size={17} />{busy ? 'Đang tạo báo cáo…' : 'Tạo báo cáo'}</button>
      </form>
      {busy && <p className="dash-report-feedback" role="status">{job?.status === 'queued' ? 'Yêu cầu đã được đưa vào hàng đợi.' : 'Đang chuẩn bị tệp báo cáo.'}</p>}
      {(error || job?.status === 'failed') && <p className="dash-report-feedback dash-error-text" role="alert">{error || (job?.status === 'failed' ? job.message : '')}</p>}
      {artifact && <div className="dash-report-result">
        <p role="status"><Icon name="check" size={18} />Báo cáo đã sẵn sàng.</p>
        {artifact.kind === 'download' && (remoteHref
          ? <a className="dash-button" href={remoteHref} download={artifact.fileName}><Icon name="download" size={17} />Tải tệp {job?.format === 'xlsx' ? 'Excel' : 'PDF'}</a>
          : <span className="dash-error-text" role="alert">Đường dẫn tải xuống không hợp lệ.</span>)}
        {artifact.kind === 'spreadsheet' && <button type="button" className="dash-button" onClick={() => void downloadSpreadsheet(artifact.sheet, artifact.fileName)}>
          <Icon name="download" size={17} />Tải tệp Excel
        </button>}
        {artifact.kind === 'print' && <button type="button" className="dash-button" onClick={() => window.print()}>
          <Icon name="download" size={17} />In / lưu PDF
        </button>}
      </div>}
    </section>
    {artifact?.kind === 'print' && printSheet(artifact.sheet)}
  </>;
}
