import { nameWithCode } from '../../shared/names';
import type { HistoryItem } from './history-api';
import { flattenValue } from './history-diff';
import { describeAction, describeRecordType, missingRecordText } from './history-words';

export const systemName = 'Phòng ban của Trường';

type Entry = Pick<HistoryItem, 'action' | 'recordType' | 'recordName' | 'oldValue' | 'newValue' | 'names'>;

/** "Duyệt đơn từ" becomes "đã duyệt đơn từ", to follow the name of the person. */
export function describeDeed(action: string): string {
  const label = describeAction(action);
  return `đã ${label.charAt(0).toLocaleLowerCase('vi-VN')}${label.slice(1)}`;
}

/** An export is saved with the person who took it, but it is about a report. */
export function describeSubject({ action, recordType }: Pick<Entry, 'action' | 'recordType'>): string {
  return action === 'report.exported' ? 'Báo cáo' : describeRecordType(recordType);
}

/** The record by name. One that is gone is known by what its history still says about it. */
export function describeRecord(item: Entry): string {
  const values = { ...flattenValue(item.oldValue), ...flattenValue(item.newValue) };
  const text = (key: string) => typeof values[key] === 'string' ? values[key] : null;
  if (item.action === 'report.exported') return text('report') ?? describeRecordType(item.recordType);
  if (item.recordName) return item.recordName;
  const nameOf = (key: string) => item.names[text(key) ?? ''];
  const saved = nameWithCode(text('name') ?? text('title') ?? text('titleVi') ?? nameOf('courseId'), text('code') ?? text('classCode'))
    || nameOf('userId') || nameOf('viceDeanId');
  return saved || `${missingRecordText} (${describeRecordType(item.recordType).toLocaleLowerCase('vi-VN')})`;
}
