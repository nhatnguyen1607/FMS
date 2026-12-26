import { useCallback, useEffect, useRef } from 'react';

export const unsavedChangesMessage = 'Nội dung đang soạn chưa được lưu. Bạn có muốn rời đi không?';

const unsavedForms = new Set<symbol>();

function keepTabOpen(event: BeforeUnloadEvent) {
  event.preventDefault();
}

/** Returns what to call once the text is saved or given up. */
export function registerUnsavedChanges(): () => void {
  const form = Symbol('unsaved form');
  unsavedForms.add(form);
  window.addEventListener('beforeunload', keepTabOpen);
  return () => {
    unsavedForms.delete(form);
    if (unsavedForms.size === 0) window.removeEventListener('beforeunload', keepTabOpen);
  };
}

/** Asks only when a form has text that is not saved. */
export function confirmLeaving(): boolean {
  return unsavedForms.size === 0 || window.confirm(unsavedChangesMessage);
}

/** Guards a form while it is dirty. Call the result right after saving, before the screen changes. */
export function useUnsavedChanges(dirty: boolean): () => void {
  const release = useRef<() => void>(() => {});
  useEffect(() => {
    if (!dirty) return;
    release.current = registerUnsavedChanges();
    return () => release.current();
  }, [dirty]);
  return useCallback(() => release.current(), []);
}
