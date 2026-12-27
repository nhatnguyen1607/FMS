import { useEffect, useRef, useState } from 'react';

/** What is wrong with each field of a form. A field that is right has no entry. */
export type Problems<Field extends string = string> = Partial<Record<Field, string>>;

export function listProblems<Field extends string>(checks: Partial<Record<Field, string | false>>): Problems<Field> {
  return Object.fromEntries(Object.entries(checks).filter(([, problem]) => problem)) as Problems<Field>;
}

const wrongPlaces = '[aria-invalid="true"], .workspace-field-error[tabindex]';

/**
 * Shows every problem from the first failed attempt on and drops each one as soon as it is corrected.
 * A form that opens takes the focus to its heading. A failed attempt takes it to the first wrong field.
 */
export function useFormProblems<Field extends string>(found: Problems<Field>) {
  const form = useRef<HTMLFormElement>(null);
  const [attempts, setAttempts] = useState(0);
  const isRight = Object.keys(found).length === 0;

  useEffect(() => {
    const heading = form.current?.querySelector<HTMLElement>('h2, h3');
    if (!heading || form.current?.contains(document.activeElement)) return;
    heading.tabIndex = -1;
    heading.focus();
  }, []);

  useEffect(() => {
    if (attempts > 0) form.current?.querySelector<HTMLElement>(wrongPlaces)?.focus();
  }, [attempts]);

  function check(): boolean {
    if (!isRight) setAttempts(count => count + 1);
    return isRight;
  }

  const shown: Problems<Field> = attempts > 0 ? found : {};
  return { form, problems: shown, check, reset: () => setAttempts(0) };
}

/** Stands inside the label, so a screen reader says it together with the field. */
export function FieldProblem({ text }: { text: string | undefined }) {
  return text ? <span className="workspace-field-error">{text}</span> : null;
}

/** For a problem of a whole group, which has no field of its own to focus. */
export function GroupProblem({ text }: { text: string | undefined }) {
  return text ? <p className="workspace-field-error" tabIndex={-1}>{text}</p> : null;
}

export const isWrong = (problem: string | undefined): true | undefined => problem ? true : undefined;
