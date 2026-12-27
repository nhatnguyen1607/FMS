import { useEffect, useId, useRef } from 'react';
import { isWrong } from './form-problems';
import { formatFileSize } from './pdf-file';
import './FileInput.css';

/** Keeps the native file input for keyboard navigation, screen readers, and focus-on-error. */
export function FileInput({ label, file, disabled, problem, onChange }: {
  label: string;
  file: File | null;
  disabled?: boolean;
  problem?: string;
  onChange: (file: File | null) => void;
}) {
  const inputId = useId();
  const problemId = useId();
  const input = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (file === null && input.current) input.current.value = '';
  }, [file]);

  function clear() {
    if (input.current) input.current.value = '';
    onChange(null);
    input.current?.focus();
  }

  return <div className="workspace-field file-input">
    <label className="workspace-field-label" htmlFor={inputId}>{label}</label>
    <div className="file-input-control">
      <span className="file-input-trigger">
        <input
          id={inputId}
          ref={input}
          className="file-input-native"
          type="file"
          accept="application/pdf,.pdf"
          disabled={disabled}
          aria-invalid={isWrong(problem)}
          aria-describedby={problem ? problemId : undefined}
          onChange={event => onChange(event.target.files?.[0] ?? null)} />
        <span className="workspace-button file-input-button" aria-hidden="true">Chọn tệp PDF</span>
      </span>
      {file ? <>
        <span className="file-input-chosen">
          <span className="file-input-name">{file.name}</span>
          <span className="workspace-muted workspace-tabular file-input-size">{formatFileSize(file.size)}</span>
        </span>
        <button
          className="workspace-button workspace-quiet file-input-clear"
          type="button"
          disabled={disabled}
          aria-label={`Bỏ chọn ${file.name}`}
          onClick={clear}>Bỏ chọn</button>
      </> : <span className="workspace-muted file-input-empty">Chưa chọn tệp nào</span>}
    </div>
    {problem && <span className="workspace-field-error" id={problemId}>{problem}</span>}
  </div>;
}
