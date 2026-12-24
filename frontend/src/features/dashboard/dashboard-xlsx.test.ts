import { crc32 } from 'node:zlib';
import { describe, expect, test } from 'vitest';
import { buildWorkbook } from './dashboard-xlsx';

function readStoredZip(buffer: ArrayBuffer) {
  const bytes = new Uint8Array(buffer);
  const view = new DataView(buffer);
  const decoder = new TextDecoder();
  // The ZIP footer has no archive comment.
  const footer = bytes.length - 22;
  expect(view.getUint32(footer, true)).toBe(0x06054b50);
  const entryCount = view.getUint16(footer + 10, true);
  let directoryEntry = view.getUint32(footer + 16, true);
  expect(directoryEntry + view.getUint32(footer + 12, true)).toBe(footer);

  return Array.from({ length: entryCount }, () => {
    expect(view.getUint32(directoryEntry, true)).toBe(0x02014b50);
    expect(view.getUint16(directoryEntry + 10, true)).toBe(0);
    const directoryCrc = view.getUint32(directoryEntry + 16, true);
    const size = view.getUint32(directoryEntry + 20, true);
    expect(view.getUint32(directoryEntry + 24, true)).toBe(size);
    const nameLength = view.getUint16(directoryEntry + 28, true);
    const extraLength = view.getUint16(directoryEntry + 30, true);
    const commentLength = view.getUint16(directoryEntry + 32, true);
    const localHeader = view.getUint32(directoryEntry + 42, true);
    const nameStart = directoryEntry + 46;
    const name = decoder.decode(bytes.subarray(nameStart, nameStart + nameLength));
    directoryEntry = nameStart + nameLength + extraLength + commentLength;

    expect(view.getUint32(localHeader, true), name).toBe(0x04034b50);
    expect(view.getUint16(localHeader + 8, true), name).toBe(0);
    expect(view.getUint32(localHeader + 18, true), name).toBe(size);
    expect(view.getUint32(localHeader + 22, true), name).toBe(size);
    const localCrc = view.getUint32(localHeader + 14, true);
    const localNameLength = view.getUint16(localHeader + 26, true);
    const localExtraLength = view.getUint16(localHeader + 28, true);
    const localNameStart = localHeader + 30;
    const localNameEnd = localNameStart + localNameLength;
    expect(decoder.decode(bytes.subarray(localNameStart, localNameEnd))).toBe(name);
    const dataStart = localNameEnd + localExtraLength;
    const data = bytes.subarray(dataStart, dataStart + size);
    expect(data.length, name).toBe(size);

    return { name, data, localCrc, directoryCrc };
  });
}

describe('dashboard workbook export', () => {
  test('exports the five XLSX parts with valid checksums and preserves cell types', async () => {
    const workbook = buildWorkbook({
      title: 'Kiểm định',
      subtitle: 'Học kỳ 1',
      rows: [[12.5, 'Khoa & <Lab>', null]],
    });

    expect(workbook.type).toBe('application/vnd.openxmlformats-officedocument.spreadsheetml.sheet');
    const entries = readStoredZip(await workbook.arrayBuffer());
    expect(entries.map(entry => entry.name).sort()).toEqual([
      '[Content_Types].xml',
      '_rels/.rels',
      'xl/_rels/workbook.xml.rels',
      'xl/workbook.xml',
      'xl/worksheets/sheet1.xml',
    ]);

    for (const { name, data, localCrc, directoryCrc } of entries) {
      const checksum = crc32(data);
      expect(localCrc, `${name} local header CRC-32`).toBe(checksum);
      expect(directoryCrc, `${name} central directory CRC-32`).toBe(checksum);
    }

    const worksheet = entries.find(entry => entry.name === 'xl/worksheets/sheet1.xml');
    const xml = new TextDecoder().decode(worksheet?.data);
    const text = (value: string) => `<c t="inlineStr"><is><t>${value}</t></is></c>`;
    expect(xml.replaceAll(' xml:space="preserve"', '')).toContain([
      `<row r="1">${text('Kiểm định')}</row>`,
      `<row r="2">${text('Học kỳ 1')}</row>`,
      '<row r="3"></row>',
      `<row r="4"><c><v>12.5</v></c>${text('Khoa &amp; &lt;Lab&gt;')}<c/></row>`,
    ].join(''));
  });
});
