import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import { confirmLeaving, registerUnsavedChanges, unsavedChangesMessage } from './unsaved-changes';

describe('unsaved changes', () => {
  const confirm = vi.fn<(message: string) => boolean>();
  let page: EventTarget;

  function closeTab(): Event {
    const event = new Event('beforeunload', { cancelable: true });
    page.dispatchEvent(event);
    return event;
  }

  beforeEach(() => {
    confirm.mockReset();
    page = new EventTarget();
    vi.stubGlobal('window', Object.assign(page, { confirm }));
  });
  afterEach(() => vi.unstubAllGlobals());

  test('asks nothing without changes', () => {
    expect(confirmLeaving()).toBe(true);
    expect(closeTab().defaultPrevented).toBe(false);
    expect(confirm).not.toHaveBeenCalled();
  });

  test('follows the answer while a form has changes', () => {
    const release = registerUnsavedChanges();
    confirm.mockReturnValueOnce(false).mockReturnValueOnce(true);
    expect(confirmLeaving()).toBe(false);
    expect(confirmLeaving()).toBe(true);
    expect(confirm).toHaveBeenCalledWith(unsavedChangesMessage);
    expect(closeTab().defaultPrevented).toBe(true);
    release();
  });

  test('asks until every form is saved', () => {
    const saveFirst = registerUnsavedChanges();
    const saveSecond = registerUnsavedChanges();
    saveFirst();
    saveFirst();
    expect(closeTab().defaultPrevented).toBe(true);
    saveSecond();
    expect(confirmLeaving()).toBe(true);
    expect(closeTab().defaultPrevented).toBe(false);
    expect(confirm).not.toHaveBeenCalled();
  });
});
