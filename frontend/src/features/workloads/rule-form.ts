import { listProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
import { formatNumber } from '../../shared/format-number';
import { nameNumber, researchCategories, researchHoursPrefix } from '../../shared/faculty-numbers';
import type { FacultyRule, RuleValue } from './workloads-api';

export const sizeCode = 'K_SIZE';

/** The largest number only catches typing mistakes. The server checks the same bounds. */
export type RuleField = { code: string; unit: string; smallest: number; largest: number; whole?: boolean };
export type RuleGroup = { name: string; note: string; fields: RuleField[] };

const weight = (code: string): RuleField => ({ code, unit: '%', smallest: 0, largest: 100 });

export const ruleGroups: RuleGroup[] = [
  {
    name: 'Giảng dạy', note: 'Giờ của một lớp = số tín chỉ × số giờ mỗi tín chỉ × hệ số sĩ số × hệ số ngôn ngữ.',
    fields: [
      { code: 'HOURS_PER_CREDIT', unit: 'giờ', smallest: 0, largest: 100 },
      { code: sizeCode, unit: '', smallest: 0, largest: 10 },
      { code: 'K_LANG_VI', unit: '', smallest: 0, largest: 10 },
      { code: 'K_LANG_EN', unit: '', smallest: 0, largest: 10 },
    ],
  },
  {
    name: 'Khóa luận', note: 'Ba trọng số cộng lại đúng 100%. Khi trọng số và mức điểm đạt được duyệt, FMS tính điểm cuối và kết quả.',
    fields: [
      { code: 'THESIS_HOURS', unit: 'giờ', smallest: 0, largest: 1000 },
      { code: 'SUPERVISED_THESES', unit: 'khóa luận', smallest: 1, largest: 1000, whole: true },
      ...['THESIS_WEIGHT_SUPERVISOR', 'THESIS_WEIGHT_REVIEWER', 'THESIS_WEIGHT_COUNCIL'].map(weight),
      { code: 'PASS_MARK', unit: 'điểm', smallest: 0, largest: 10 },
    ],
  },
  {
    name: 'Nghiên cứu', note: 'Giờ của một công trình được chia theo vai trò của các tác giả. Chỉ tiêu bài ISI và Scopus là mục tiêu năm của Khoa, không tính thành giờ.',
    fields: [
      ...Object.keys(researchCategories).map(id => ({ code: `${researchHoursPrefix}${id}`, unit: 'giờ', smallest: 0, largest: 5000 })),
      weight('LEAD_AUTHOR_SHARE'),
      { code: 'INDEXED_PAPER_TARGET', unit: 'bài', smallest: 1, largest: 10000, whole: true },
    ],
  },
];

const fields = ruleGroups.flatMap(group => group.fields);
const weightCodes = fields.filter(({ code }) => code.startsWith('THESIS_WEIGHT_')).map(({ code }) => code);

export type SizeTier = { from: string; value: string };
export type RuleForm = { values: Record<string, string>; sizes: SizeTier[] };
export type RuleInput = Pick<RuleValue, 'code' | 'value'> & { min?: number };

const typed = (value: number) => String(value).replace('.', ',');

export function readForm(rules: readonly FacultyRule[]): RuleForm {
  const sizes = rules.filter(({ rule }) => rule.code === sizeCode).map(({ rule }) => ({ from: String(rule.min ?? 0), value: typed(rule.value) }));
  return {
    values: Object.fromEntries(rules.filter(({ rule }) => rule.code !== sizeCode).map(({ rule }) => [rule.code, typed(rule.value)])),
    sizes: sizes.length > 0 ? sizes : [{ from: '0', value: '' }],
  };
}

/** Accepts a comma or a point and at most two decimals. */
export function parseNumber(text: string): number | null {
  return /^\d{1,5}([.,]\d{1,2})?$/.test(text.trim()) ? Number(text.trim().replace(',', '.')) : null;
}

/** Emptying numbers that were saved is a change, an untouched empty form is not. */
export const hasNothingToSave = (saved: readonly FacultyRule[], rules: readonly RuleInput[]): boolean => saved.length === 0 && rules.length === 0;

/** The place of a problem of the size tier at this position, as opposed to the code of a number. */
export const tierField = (index: number, part: keyof SizeTier) => `${sizeCode}-${index}-${part}`;

/** The numbers to send and what is wrong by the code of the number. An empty field means that the number is not decided. */
export function readRules({ values, sizes }: RuleForm): { rules: RuleInput[]; problems: Problems } {
  const checks: Record<string, string | false> = {};
  const rules: RuleInput[] = [];
  for (const field of fields.filter(({ code }) => code !== sizeCode)) {
    const text = values[field.code]?.trim() ?? '';
    if (text === '') continue;
    const value = parseAllowed(text, field);
    if (value === null) checks[field.code] = describeBounds(field);
    else rules.push({ code: field.code, value });
  }
  const weights = rules.filter(({ code }) => weightCodes.includes(code));
  // Whole hundredths, because decimals such as 33,3 do not add up exactly.
  const total = weights.reduce((sum, { value }) => sum + Math.round(value * 100), 0);
  if (!weightCodes.some(code => checks[code]) && weights.length > 0 && (weights.length < weightCodes.length || total !== 10000)) {
    const place = weightCodes.find(code => !weights.some(weight => weight.code === code)) ?? weightCodes[0];
    checks[place] = 'Hãy nhập đủ ba trọng số điểm khóa luận, tổng đúng 100%.';
  }

  if (sizes.some(({ value }) => value.trim() !== '')) {
    const field = fields.find(({ code }) => code === sizeCode)!;
    for (const [index, size] of sizes.entries()) {
      const min = /^\d{1,4}$/.test(size.from.trim()) ? Number(size.from) : null;
      const value = parseAllowed(size.value, field);
      if (value === null) checks[tierField(index, 'value')] = describeBounds(field);
      if (min === null || min > 1000 || (index === 0 ? min !== 0 : min <= Number(sizes[index - 1].from)))
        checks[tierField(index, 'from')] = 'Mỗi bậc sĩ số phải bắt đầu từ một số nguyên lớn hơn bậc trước, tối đa 1.000 sinh viên.';
      else if (value !== null) rules.push({ code: sizeCode, min, value });
    }
  }
  const problems = listProblems(checks);
  return { rules: Object.keys(problems).length > 0 ? [] : rules, problems };
}

function parseAllowed(text: string, { smallest, largest, whole }: RuleField): number | null {
  const value = parseNumber(text);
  return value !== null && value >= smallest && value <= largest && (!whole || Number.isInteger(value)) ? value : null;
}

function describeBounds({ code, smallest, largest, whole }: RuleField): string {
  return `${nameNumber(code)} phải là số ${whole ? 'nguyên ' : ''}từ ${formatNumber(smallest)} đến ${formatNumber(largest)}${whole ? '' : ', tối đa hai chữ số thập phân'}.`;
}

export function describeSize({ min, max }: Pick<RuleValue, 'min' | 'max'>): string {
  return max === null ? `Từ ${formatNumber(min ?? 0)} sinh viên` : `Từ ${formatNumber(min ?? 0)} đến ${formatNumber(max)} sinh viên`;
}

/** How many numbers are approved, waiting and not entered. All size tiers count as one number. */
export function countRules(rules: readonly FacultyRule[]): { approved: number; waiting: number; missing: number } {
  const waiting = new Set(rules.filter(({ approvedAt }) => approvedAt === null).map(({ rule }) => rule.code));
  const entered = new Set(rules.map(({ rule }) => rule.code));
  return { approved: entered.size - waiting.size, waiting: waiting.size, missing: fields.length - entered.size };
}
