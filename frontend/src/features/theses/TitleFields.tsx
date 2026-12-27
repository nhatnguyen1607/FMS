import { FieldProblem, isWrong } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';

const longestTitle = 300;

export type Titles = { titleVi: string; titleEn: string };

export function TitleFields({ titles, problems = {}, onChange }: { titles: Titles; problems?: Problems<keyof Titles>; onChange: (titles: Titles) => void }) {
  return <div className="workspace-form-grid">
    <label>Tên đề tài tiếng Việt
      <textarea rows={2} maxLength={longestTitle} value={titles.titleVi} aria-invalid={isWrong(problems.titleVi)} onChange={event => onChange({ ...titles, titleVi: event.target.value })} />
      <FieldProblem text={problems.titleVi} />
    </label>
    <label>Tên đề tài tiếng Anh
      <textarea rows={2} maxLength={longestTitle} lang="en" value={titles.titleEn} aria-invalid={isWrong(problems.titleEn)} onChange={event => onChange({ ...titles, titleEn: event.target.value })} />
      <FieldProblem text={problems.titleEn} />
    </label>
  </div>;
}
