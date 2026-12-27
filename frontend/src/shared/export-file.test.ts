import { afterEach, describe, expect, test, vi } from 'vitest';
import { downloadExcel, parseDownloadName, runExport } from './export-file';

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('parseDownloadName', () => {
  test('uses fallback when header is missing or empty', () => {
    expect(parseDownloadName(null, 'mac-dinh.xlsx')).toBe('mac-dinh.xlsx');
    expect(parseDownloadName('', 'mac-dinh.xlsx')).toBe('mac-dinh.xlsx');
    expect(parseDownloadName('attachment; filename=""', 'mac-dinh.xlsx')).toBe('mac-dinh.xlsx');
  });

  test('reads quoted and unquoted filenames and strips directory prefixes', () => {
    expect(parseDownloadName('attachment; filename="giang-vien.xlsx"', 'f.xlsx')).toBe('giang-vien.xlsx');
    expect(parseDownloadName('attachment; filename=khoa-luan.xlsx', 'f.xlsx')).toBe('khoa-luan.xlsx');
    expect(parseDownloadName('attachment; filename="../dir\\de-cuong.xlsx"', 'f.xlsx')).toBe('de-cuong.xlsx');
  });

  test('prefers UTF-8 filename* when present', () => {
    const header = 'attachment; filename="fallback.xlsx"; filename*=UTF-8\'\'gio-ca-nam-2026.xlsx';
    expect(parseDownloadName(header, 'f.xlsx')).toBe('gio-ca-nam-2026.xlsx');
    const encoded = 'attachment; filename*=UTF-8\'\'bao%20cao.xlsx';
    expect(parseDownloadName(encoded, 'f.xlsx')).toBe('bao cao.xlsx');
  });
});

describe('downloadExcel', () => {
  test('throws the server detail message when export fails', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(
      Response.json({ detail: 'Có hơn 20.000 dòng. Hãy lọc bớt rồi xuất lại.' }, { status: 409 }),
    ));
    await expect(downloadExcel('/lecturers/export', 'giang-vien.xlsx', new AbortController().signal))
      .rejects.toThrow('Có hơn 20.000 dòng. Hãy lọc bớt rồi xuất lại.');
  });

  test('saves the file under the server filename when export succeeds', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response('xlsx-data', {
      status: 200,
      headers: { 'Content-Disposition': 'attachment; filename="tu-may-chu.xlsx"' },
    }));
    vi.stubGlobal('fetch', fetchMock);
    const click = vi.fn();
    const remove = vi.fn();
    const link = { href: '', download: '', click, remove };
    vi.stubGlobal('document', {
      createElement: vi.fn(() => link),
      body: { appendChild: vi.fn() },
    });
    vi.stubGlobal('URL', {
      createObjectURL: vi.fn(() => 'blob:mock'),
      revokeObjectURL: vi.fn(),
    });

    const name = await downloadExcel('/lecturers/export?search=an', 'giang-vien.xlsx', new AbortController().signal);
    expect(name).toBe('tu-may-chu.xlsx');
    expect(link.download).toBe('tu-may-chu.xlsx');
    expect(click).toHaveBeenCalledOnce();
    expect(remove).toHaveBeenCalledOnce();
    expect(fetchMock).toHaveBeenCalledWith('/api/v1/lecturers/export?search=an', {
      method: 'GET',
      cache: 'no-store',
      headers: { 'X-FMS-Request': '1' },
      signal: expect.any(AbortSignal),
    });
  });
});

describe('runExport', () => {
  test('ignores a second export while the first is in flight', async () => {
    let rejectFirst!: (reason: unknown) => void;
    const fetchMock = vi.fn().mockReturnValue(new Promise<Response>((_, reject) => { rejectFirst = reject; }));
    vi.stubGlobal('fetch', fetchMock);
    const active = { current: null as AbortController | null };
    const view = { setExporting: vi.fn(), setError: vi.fn() };

    const first = runExport(active, '/lecturers/export', 'giang-vien.xlsx', view);
    const second = await runExport(active, '/lecturers/export', 'giang-vien.xlsx', view);

    expect(second).toBe(false);
    expect(fetchMock).toHaveBeenCalledTimes(1);

    rejectFirst(new Error('Lỗi xuất.'));
    expect(await first).toBe(false);
    expect(active.current).toBeNull();
    expect(view.setError).toHaveBeenLastCalledWith('Lỗi xuất.');
  });

  test('shows no error when an export is aborted', async () => {
    let rejectRequest!: (reason: unknown) => void;
    vi.stubGlobal('fetch', vi.fn().mockReturnValue(new Promise<Response>((_, reject) => { rejectRequest = reject; })));
    const active = { current: null as AbortController | null };
    const view = { setExporting: vi.fn(), setError: vi.fn() };

    const running = runExport(active, '/lecturers/export', 'giang-vien.xlsx', view);
    active.current?.abort();
    rejectRequest(Object.assign(new Error('Aborted'), { name: 'AbortError' }));

    expect(await running).toBe(false);
    expect(active.current).toBeNull();
    expect(view.setError.mock.calls).toEqual([['']]);
  });
});
