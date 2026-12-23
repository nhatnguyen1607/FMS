import type { ReportCell, ReportSheet } from './dashboard-api';

const encoder = new TextEncoder();
const namespace = 'http://schemas.openxmlformats.org';
const packageRelationships = `${namespace}/package/2006/relationships`;
const officeRelationships = `${namespace}/officeDocument/2006/relationships`;
const spreadsheetNamespace = `${namespace}/spreadsheetml/2006/main`;

function escapeXml(text: string) {
  return text.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');
}

function sheetXml(report: ReportSheet) {
  const rows: ReportCell[][] = [[report.title], [report.subtitle], [], ...report.rows];
  const sheetData = rows.map((row, index) => {
    const cells = row.map(value => {
      if (value === null) return '<c/>';
      if (typeof value === 'number') return `<c><v>${value}</v></c>`;
      return `<c t="inlineStr"><is><t xml:space="preserve">${escapeXml(value)}</t></is></c>`;
    }).join('');
    return `<row r="${index + 1}">${cells}</row>`;
  }).join('');
  return `<worksheet xmlns="${spreadsheetNamespace}"><cols><col min="1" max="2" width="48" customWidth="1"/><col min="3" max="5" width="24" customWidth="1"/></cols><sheetData>${sheetData}</sheetData></worksheet>`;
}

function crc32(bytes: Uint8Array) {
  let value = 0xffffffff;
  for (const byte of bytes) {
    value ^= byte;
    for (let i = 0; i < 8; i++) value = (value >>> 1) ^ (0xedb88320 & -(value & 1));
  }
  return (value ^ 0xffffffff) >>> 0;
}

// An XLSX is a ZIP package of XML parts. The preview stores the small parts without compression.
function zip(parts: [string, string][]) {
  const local: Uint8Array<ArrayBuffer>[] = [];
  const directory: Uint8Array<ArrayBuffer>[] = [];
  let offset = 0;
  let directoryLength = 0;
  for (const [path, content] of parts) {
    const name = encoder.encode(path);
    const data = encoder.encode(`<?xml version="1.0" encoding="UTF-8"?>${content}`);
    const checksum = crc32(data);
    const header = new Uint8Array(30 + name.length);
    const entry = new Uint8Array(46 + name.length);
    const fileHeader = new DataView(header.buffer);
    const centralHeader = new DataView(entry.buffer);
    fileHeader.setUint32(0, 0x04034b50, true);
    fileHeader.setUint16(4, 20, true);
    fileHeader.setUint16(12, 33, true);
    fileHeader.setUint32(14, checksum, true);
    fileHeader.setUint32(18, data.length, true);
    fileHeader.setUint32(22, data.length, true);
    fileHeader.setUint16(26, name.length, true);
    header.set(name, 30);
    centralHeader.setUint32(0, 0x02014b50, true);
    centralHeader.setUint16(4, 20, true);
    centralHeader.setUint16(6, 20, true);
    centralHeader.setUint16(14, 33, true);
    centralHeader.setUint32(16, checksum, true);
    centralHeader.setUint32(20, data.length, true);
    centralHeader.setUint32(24, data.length, true);
    centralHeader.setUint16(28, name.length, true);
    centralHeader.setUint32(42, offset, true);
    entry.set(name, 46);
    local.push(header, data);
    directory.push(entry);
    offset += header.length + data.length;
    directoryLength += entry.length;
  }
  const end = new Uint8Array(22);
  const footer = new DataView(end.buffer);
  footer.setUint32(0, 0x06054b50, true);
  footer.setUint16(8, parts.length, true);
  footer.setUint16(10, parts.length, true);
  footer.setUint32(12, directoryLength, true);
  footer.setUint32(16, offset, true);
  return new Blob([...local, ...directory, end], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
}

export function buildWorkbook(sheet: ReportSheet) {
  return zip([
    ['[Content_Types].xml', `<Types xmlns="${namespace}/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>`],
    ['_rels/.rels', `<Relationships xmlns="${packageRelationships}"><Relationship Id="rId1" Type="${officeRelationships}/officeDocument" Target="xl/workbook.xml"/></Relationships>`],
    ['xl/workbook.xml', `<workbook xmlns="${spreadsheetNamespace}" xmlns:r="${officeRelationships}"><sheets><sheet name="Kiểm định" sheetId="1" r:id="rId1"/></sheets></workbook>`],
    ['xl/_rels/workbook.xml.rels', `<Relationships xmlns="${packageRelationships}"><Relationship Id="rId1" Type="${officeRelationships}/worksheet" Target="worksheets/sheet1.xml"/></Relationships>`],
    ['xl/worksheets/sheet1.xml', sheetXml(sheet)],
  ]);
}
