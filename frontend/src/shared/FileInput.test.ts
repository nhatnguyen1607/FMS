import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, test } from 'vitest';
import { FileInput } from './FileInput';

function renderFileInput(props: Partial<Parameters<typeof FileInput>[0]> = {}) {
  return renderToStaticMarkup(createElement(FileInput, {
    label: 'Tệp minh chứng PDF',
    file: null,
    onChange: () => {},
    ...props,
  }));
}

describe('FileInput', () => {
  test('links the label to a native PDF input with a Vietnamese trigger and empty note', () => {
    const html = renderFileInput();
    const labelMatch = html.match(/<label[^>]*for="([^"]+)"[^>]*>Tệp minh chứng PDF<\/label>/);
    expect(labelMatch).not.toBeNull();
    const inputId = labelMatch![1];
    expect(html).toContain(`id="${inputId}"`);
    expect(html).toContain('type="file"');
    expect(html).toContain('accept="application/pdf,.pdf"');
    expect(html).toContain('Chọn tệp PDF');
    expect(html).toContain('Chưa chọn tệp nào');
    expect(html).not.toContain('aria-invalid=');
    expect(html).not.toContain('Bỏ chọn');
  });

  test('shows the file name, formatted size, and a remove button outside the label', () => {
    const file = new File(['x'.repeat(2048)], 'de-cuong.pdf', { type: 'application/pdf' });
    const html = renderFileInput({ file });
    const labelEnd = html.indexOf('</label>');
    const clearIndex = html.indexOf('aria-label="Bỏ chọn de-cuong.pdf"');
    expect(html).toContain('de-cuong.pdf');
    expect(html).toContain('2 KB');
    expect(clearIndex).toBeGreaterThan(labelEnd);
    expect(html).toContain('>Bỏ chọn</button>');
  });

  test('sets aria-invalid and links aria-describedby to the field problem', () => {
    const html = renderFileInput({ problem: 'Hãy chọn một tệp PDF.' });
    const describedMatch = html.match(/aria-describedby="([^"]+)"/);
    expect(describedMatch).not.toBeNull();
    const problemId = describedMatch![1];
    expect(html).toContain('aria-invalid="true"');
    expect(html).toContain(`<span class="workspace-field-error" id="${problemId}">Hãy chọn một tệp PDF.</span>`);
  });

  test('disables both the native input and the remove button when disabled', () => {
    const file = new File(['x'], 'minh-chung.pdf', { type: 'application/pdf' });
    const html = renderFileInput({ file, disabled: true });
    expect(html).toMatch(/<input[^>]*disabled=""/);
    expect(html).toMatch(/<button[^>]*disabled=""/);
  });
});
