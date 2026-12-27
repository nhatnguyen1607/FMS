/** On a phone every record is a block of its own, so a page holds fewer of them. */
export const listPageSize = globalThis.matchMedia?.('(max-width: 640px)').matches ? 10 : 20;
export const searchMaxLength = 100;

export type Page<T> = { items: T[]; total: number; page: number; pageSize: number };

type Paged = { page: number };
type PlaceFilters = { facultyId: string; departmentId: string };

export function hasActiveFilters<Query extends Paged>({ page, ...filters }: Query): boolean {
  return Object.values<unknown>(filters).some(value => typeof value === 'string' && value.trim() !== '');
}

/** Another filter gives another list, so it starts at page 1 again. */
export function changeFilters<Query extends Paged>(query: Query, changes: Partial<Omit<Query, 'page'>>): Query {
  return { ...query, ...changes, page: 1 };
}

function isKnown(id: string, places: readonly { id: string }[]): boolean {
  return id === '' || places.some(place => place.id === id);
}

/** A faculty or department can be deleted while the list still filters by it. Returns the same query when nothing is missing. */
export function dropDeletedPlaces<Query extends Paged & PlaceFilters>(
  query: Query, faculties: readonly { id: string }[], departments: readonly { id: string }[],
): Query {
  if (!isKnown(query.facultyId, faculties)) return { ...query, facultyId: '', departmentId: '', page: 1 };
  return dropDeletedDepartment(query, departments);
}

/** For a list inside one faculty. */
export function dropDeletedDepartment<Query extends Paged & Pick<PlaceFilters, 'departmentId'>>(
  query: Query, departments: readonly { id: string }[],
): Query {
  return isKnown(query.departmentId, departments) ? query : { ...query, departmentId: '', page: 1 };
}

/** A filter without a value is left out. */
function readFilters(filters: Record<string, string | undefined>): URLSearchParams {
  const parameters = new URLSearchParams();
  for (const [name, value] of Object.entries(filters)) {
    const text = value?.trim();
    if (text) parameters.set(name, text);
  }
  return parameters;
}

/** The address of one page of a list. */
export function listPath(path: string, filters: Record<string, string | undefined>, page = 1, pageSize = listPageSize): string {
  const parameters = readFilters(filters);
  parameters.set('page', String(page));
  parameters.set('pageSize', String(pageSize));
  return `${path}?${parameters}`;
}

/** The address of a file with every row of a list. */
export function exportPath(path: string, filters: Record<string, string | undefined>): string {
  const parameters = readFilters(filters).toString();
  return parameters ? `${path}?${parameters}` : path;
}

export function countPages(total: number, pageSize = listPageSize): number {
  return Math.max(1, Math.ceil(total / pageSize));
}

export function pageRange(page: number, itemCount: number, pageSize = listPageSize): { first: number; last: number } {
  const before = (page - 1) * pageSize;
  return { first: before + 1, last: before + itemCount };
}
