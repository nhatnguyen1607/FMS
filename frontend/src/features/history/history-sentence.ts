import { nameWithCode } from '../../shared/names';
import type { HistoryItem } from './history-api';
import { flattenValue } from './history-diff';
import { describeAction, describeRecordType, missingRecordText, refusalLabels } from './history-words';

const officesName = 'Phòng ban của Trường';
const systemName = 'Hệ thống';
const strangerName = 'Người chưa xác định';

type Entry = Pick<HistoryItem, 'action' | 'recordType' | 'recordName' | 'oldValue' | 'newValue' | 'names'>;

/** Who did it. A refused person may be known by the email only, and some entries come from no person at all. */
export function describeActor({ action, person, newValue }: Pick<HistoryItem, 'action' | 'person' | 'newValue'>): string {
  if (person) return person.name;
  if (action === 'delegation.expired') return systemName;
  if (action !== 'user.sign_in_refused') return officesName;
  const { email } = flattenValue(newValue);
  return typeof email === 'string' ? email : strangerName;
}

/** "Duyệt đơn từ" becomes "đã duyệt đơn từ", to follow the name of the person. */
export function describeDeed(action: string): string {
  const label = describeAction(action);
  return `đã ${label.charAt(0).toLocaleLowerCase('vi-VN')}${label.slice(1)}`;
}

/** The record by name, empty for a sign-in and a load of data. One that is gone is known by what its history still says about it. */
export function describeRecord(item: Entry): string {
  const values = { ...flattenValue(item.oldValue), ...flattenValue(item.newValue) };
  const text = (key: string) => typeof values[key] === 'string' ? values[key] : null;
  if (item.recordType === 'school_data') return '';
  if (item.recordType === 'sign_ins') return refusalLabels[text('refusal') ?? ''] ?? '';
  if (item.action === 'report.exported') return text('report') ?? describeRecordType(item.recordType);
  const nameOf = (key: string) => item.names[text(key) ?? ''];
  if (item.action === 'file.downloaded') return [item.recordName ?? 'Tệp', nameOf('recordId')].filter(Boolean).join(' của ');
  if (item.recordName) return item.recordName;
  const saved = nameWithCode(text('name') ?? text('title') ?? text('titleVi') ?? nameOf('courseId'), text('code') ?? text('classCode'))
    || nameOf('userId') || nameOf('viceDeanId');
  return saved || `${missingRecordText} (${describeRecordType(item.recordType).toLocaleLowerCase('vi-VN')})`;
}
