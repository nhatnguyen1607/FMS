/** People read the name. The code stays beside it because other papers of the school use it. */
export function nameWithCode(name: string | null | undefined, code: string | null | undefined): string {
  if (!name) return code ?? '';
  return code && code !== name ? `${name} (${code})` : name;
}
