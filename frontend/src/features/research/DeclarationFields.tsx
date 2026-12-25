import { YearFilter } from '../../shared/YearFilter';
import type { Declaration } from './declaration-form';
import { authorRoles, categories } from './research-api';

export function DeclarationFields({ declaration, years, fileLabel, onChange, onFile }: {
  declaration: Declaration; years: readonly number[]; fileLabel: string; onChange: (declaration: Declaration) => void; onFile: (file: File | null) => void;
}) {
  const change = (changes: Partial<Declaration>) => onChange({ ...declaration, ...changes });
  return <>
    <label>Tên công trình
      <textarea rows={2} maxLength={500} value={declaration.title} onChange={event => change({ title: event.target.value })} />
    </label>
    <div className="workspace-form-grid">
      <YearFilter years={years} value={declaration.academicYear} onChange={academicYear => change({ academicYear })} />
      <label>Loại công trình
        <select value={declaration.category} onChange={event => change({ category: event.target.value as Declaration['category'] })}>
          <option value="">Chọn loại công trình</option>
          {Object.entries(categories).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
        </select>
      </label>
      <label>DOI hoặc mã số đề tài
        <input type="text" maxLength={150} value={declaration.doiOrCode} onChange={event => change({ doiOrCode: event.target.value })} />
      </label>
      <label>ISSN hoặc ISBN (nếu có)
        <input type="text" maxLength={50} value={declaration.issnIsbn} onChange={event => change({ issnIsbn: event.target.value })} />
      </label>
      <label>Vai trò của bạn
        <select value={declaration.role} onChange={event => change({ role: event.target.value as Declaration['role'] })}>
          <option value="">Chọn vai trò</option>
          {Object.entries(authorRoles).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
        </select>
      </label>
      <label>Tổng số tác giả
        <input type="text" inputMode="numeric" maxLength={4} value={declaration.totalAuthors} onChange={event => change({ totalAuthors: event.target.value })} />
      </label>
    </div>
    <p className="workspace-hint">Tổng số tác giả gồm cả người ngoài Khoa và ngoài trường, dùng để chia giờ.</p>
    <label>{fileLabel}
      <input type="file" accept="application/pdf,.pdf" onChange={event => onFile(event.target.files?.[0] ?? null)} />
    </label>
  </>;
}
