import { nameNumber } from '../../shared/faculty-numbers';
import { formatMoney, formatNumber } from '../../shared/format-number';
import { academicYearName, formatTime, formatDay } from '../../shared/semesters';
import { describePeriods, weekdayName } from '../../shared/timetable';
import {
  academicRankLabels,
  categoryLabels,
  classTypeLabels,
  degreeLabels,
  describeField,
  describeKind,
  describeRecordType,
  describeRole,
  describeStatus,
  equipmentConditionNames,
  labRoomStateNames,
  languageLabels,
  hiddenCodeText,
  milestoneNames,
  missingFileText,
  missingRecordText,
  portfolioTextLabels,
  refusalLabels,
  requestStatuses,
  studyStatusNames,
  technicalFields,
} from './history-words';

export type DiffEntry = {
  key: string;
  label: string;
  before: string[];
  after: string[];
};

const uuidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const hashPattern = /^[0-9a-f]{32,}$/i;
const dayPattern = /^\d{4}-\d{2}-\d{2}$/;
const dateTimePattern = /^\d{4}-\d{2}-\d{2}T/;

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function isEmpty(value: unknown): boolean {
  return value === null || value === undefined;
}

function resolveName(id: string, names: Record<string, string>): string {
  return names[id] ?? names[id.toLowerCase()] ?? missingRecordText;
}

/** Lists of a program are saved without a field name. The empty side takes the name from the other one. */
function nameList(before: unknown, after: unknown): string {
  const [first] = [before, after].flatMap(value => Array.isArray(value) ? value : []);
  if (isRecord(first) && 'courseId' in first) return 'courses';
  if (isRecord(first) && 'code' in first && 'content' in first) return 'outcomes';
  return 'items';
}

const nestedFields: ReadonlySet<string> = new Set(['content', 'classChange']);

export function flattenValue(value: unknown, listName = 'items'): Record<string, unknown> {
  if (isEmpty(value)) return {};
  if (Array.isArray(value)) return { [listName]: value };
  if (!isRecord(value)) return { value };
  const result: Record<string, unknown> = {};
  for (const [key, item] of Object.entries(value)) {
    if (nestedFields.has(key) && isRecord(item)) Object.assign(result, item);
    else result[key] = item;
  }
  return result;
}

export function isSameAuditValue(a: unknown, b: unknown): boolean {
  if (isEmpty(a) && isEmpty(b)) return true;
  if (a === b) return true;
  if (Array.isArray(a) && Array.isArray(b)) {
    return a.length === b.length && a.every((item, index) => isSameAuditValue(item, b[index]));
  }
  if (isRecord(a) && isRecord(b)) {
    const keys = new Set([...Object.keys(a), ...Object.keys(b)]);
    for (const key of keys) {
      if (!isSameAuditValue(a[key], b[key])) return false;
    }
    return true;
  }
  return false;
}

function formatRuleItem(item: Record<string, unknown>): string {
  const code = typeof item.code === 'string' ? item.code : '';
  const name = code ? nameNumber(code) : 'Quy định';
  const min = typeof item.min === 'number' ? item.min : null;
  const max = typeof item.max === 'number' ? item.max : null;
  const value = typeof item.value === 'number' ? formatNumber(item.value) : String(item.value ?? '—');
  if (min !== null && max !== null) return `${name} (${formatNumber(min)}–${formatNumber(max)}): ${value}`;
  if (min !== null) return `${name} (từ ${formatNumber(min)}): ${value}`;
  if (max !== null) return `${name} (đến ${formatNumber(max)}): ${value}`;
  return `${name}: ${value}`;
}

function formatOutcomeItem(item: Record<string, unknown>, names: Record<string, string>): string {
  const code = typeof item.code === 'string' ? item.code : '';
  const content = typeof item.content === 'string' ? item.content : '';
  const links = Array.isArray(item.links) ? item.links : null;
  const suffix = links && links.length > 0 ? ` (${links.map(link => resolveName(String(link), names)).join(', ')})` : '';
  return `${code ? `${code}: ` : ''}${content}${suffix}`.trim() || '—';
}

function formatSessionItem(item: Record<string, unknown>): string {
  const weekday = typeof item.weekday === 'number' ? weekdayName(item.weekday) : '';
  const first = typeof item.firstPeriod === 'number' ? item.firstPeriod : null;
  const last = typeof item.lastPeriod === 'number' ? item.lastPeriod : null;
  const periods = first === null ? '' : describePeriods({ firstPeriod: first, lastPeriod: last ?? first });
  const room = typeof item.room === 'string' && item.room ? `phòng ${item.room}` : '';
  return [weekday, periods, room].filter(Boolean).join(', ') || '—';
}

function formatPersonRoleItem(item: Record<string, unknown>, idKey: 'id' | 'lecturerId', names: Record<string, string>): string {
  const id = typeof item[idKey] === 'string' ? item[idKey] : '';
  const person = id ? resolveName(id, names) : missingRecordText;
  const role = typeof item.role === 'string' ? describeRole(item.role) : '';
  return role ? `${person} (${role})` : person;
}

function formatCourseItem(item: Record<string, unknown>, names: Record<string, string>): string {
  const course = typeof item.courseId === 'string' ? resolveName(item.courseId, names) : missingRecordText;
  const block = typeof item.knowledgeBlock === 'string' ? item.knowledgeBlock : '';
  const semester = typeof item.plannedSemester === 'number' ? `Học kỳ ${item.plannedSemester}` : '';
  return [course, block, semester].filter(Boolean).join(' · ');
}

function formatObjectSummary(item: Record<string, unknown>, names: Record<string, string>, recordType?: string): string {
  const parts = Object.entries(item)
    .filter(([, value]) => !isEmpty(value))
    .map(([key, value]) => `${describeField(key, recordType)}: ${formatAuditValue(key, value, names, recordType).join(', ')}`);
  return parts.join('; ') || '—';
}

function formatListItem(key: string, item: unknown, index: number, names: Record<string, string>, recordType?: string): string {
  if (isRecord(item)) {
    if (key === 'rules') return formatRuleItem(item);
    if (key === 'outcomes') return formatOutcomeItem(item, names);
    if (key === 'sessions') return formatSessionItem(item);
    if (key === 'authors') return formatPersonRoleItem(item, 'id', names);
    if (key === 'members') return formatPersonRoleItem(item, 'lecturerId', names);
    if (key === 'courses' && 'courseId' in item) return formatCourseItem(item, names);
    return formatObjectSummary(item, names, recordType);
  }
  if (key === 'deadlines' && typeof item === 'string' && dayPattern.test(item)) {
    const label = milestoneNames[index] ?? `Mốc ${index + 1}`;
    return `${label}: ${formatDay(item)}`;
  }
  return formatAuditValue(key, item, names, recordType).join(', ');
}

export function formatAuditValue(key: string, value: unknown, names: Record<string, string>, recordType?: string): string[] {
  if (isEmpty(value)) return ['—'];
  if (Array.isArray(value)) {
    if (value.length === 0) return ['Không có'];
    return value.map((item, index) => formatListItem(key, item, index, names, recordType));
  }
  if (isRecord(value)) {
    const entries = Object.entries(value)
      .filter(([, nested]) => !isEmpty(nested))
      .map(([nestedKey, nested]) => `${describeField(nestedKey, recordType)}: ${formatAuditValue(nestedKey, nested, names, recordType).join(', ')}`);
    return entries.length > 0 ? entries : ['—'];
  }
  if (typeof value === 'boolean') {
    if (key === 'passes') return [value ? 'Đạt' : 'Chưa đạt'];
    if (key === 'inUse') return [value ? labRoomStateNames.inUse : labRoomStateNames.stopped];
    return [value ? 'Có' : 'Không'];
  }
  if (typeof value === 'number') {
    if (key === 'academicYear') return [academicYearName(value)];
    if (key === 'issuedYear' || key === 'firstCohort' || key === 'cohort') return [String(value)];
    if (key === 'amount') return [formatMoney(value)];
    if (key === 'plagiarismRate') return [`${formatNumber(value)}%`];
    if (key === 'step' && value >= 1 && value <= milestoneNames.length) return [milestoneNames[value - 1]];
    return [formatNumber(value)];
  }
  if (typeof value !== 'string') return [String(value)];
  if (uuidPattern.test(value)) return [names[value] ?? names[value.toLowerCase()] ?? (key === 'fileId' ? missingFileText : missingRecordText)];
  if (hashPattern.test(value)) return [hiddenCodeText];
  if (key === 'status' || key === 'state') return [describeStatus(value, recordType)];
  if (key === 'studyStatus') return [studyStatusNames[value] ?? value];
  if (key === 'condition') return [equipmentConditionNames[value] ?? value];
  if (key === 'role') return [describeRole(value)];
  if (key === 'portfolio') return [portfolioTextLabels[value] ?? value];
  if (key === 'academicRank') return [academicRankLabels[value] ?? value];
  if (key === 'degree') return [degreeLabels[value] ?? value];
  if (key === 'kind') return [describeKind(value, recordType)];
  if (key === 'recordType') return [describeRecordType(value)];
  if (key === 'refusal') return [refusalLabels[value] ?? value];
  if (key === 'result') return [requestStatuses[value] ?? value];
  if (key === 'language') return [languageLabels[value] ?? value];
  if (key === 'classType') return [classTypeLabels[value] ?? value];
  if (key === 'category') return [categoryLabels[value] ?? value];
  if (dayPattern.test(value)) return [formatDay(value)];
  if (dateTimePattern.test(value)) return [formatTime(value)];
  return [value];
}

export function diffValues(
  oldValue: unknown,
  newValue: unknown,
  names: Record<string, string>,
  recordType?: string,
): DiffEntry[] {
  const listName = nameList(oldValue, newValue);
  const before = flattenValue(oldValue, listName);
  const after = flattenValue(newValue, listName);
  const keys = [...new Set([...Object.keys(before), ...Object.keys(after)])];
  return keys
    .filter(key => !technicalFields.has(key) && !isSameAuditValue(before[key], after[key]))
    .map(key => ({
      key,
      label: describeField(key, recordType),
      before: formatAuditValue(key, before[key], names, recordType),
      after: formatAuditValue(key, after[key], names, recordType),
    }));
}
