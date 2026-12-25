const longestTitle = 300;

export type Titles = { titleVi: string; titleEn: string };

export function TitleFields({ titles, onChange }: { titles: Titles; onChange: (titles: Titles) => void }) {
  return <div className="workspace-form-grid">
    <label>Tên đề tài tiếng Việt
      <textarea rows={2} maxLength={longestTitle} value={titles.titleVi} onChange={event => onChange({ ...titles, titleVi: event.target.value })} />
    </label>
    <label>Tên đề tài tiếng Anh
      <textarea rows={2} maxLength={longestTitle} lang="en" value={titles.titleEn} onChange={event => onChange({ ...titles, titleEn: event.target.value })} />
    </label>
  </div>;
}
