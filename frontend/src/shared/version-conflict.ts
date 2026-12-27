import { useState } from 'react';
import type { ServerData } from './server-data';

type ConflictView =
  | { kind: 'none' }
  | { kind: 'error'; message: string }
  | { kind: 'conflict'; message: string }
  | { kind: 'reloaded' };

/** The version is null when the record has none yet. An undefined one means that nothing was sent or loaded again. */
type Version = string | null;

/** The refusals that a newer version solves all ask the person to load the page again. */
export function isOutdatedError(error: string): boolean {
  return error.includes('tải lại trang');
}

export function readVersionConflict({ sentVersion, reloadedFrom, version, error, loading }: {
  sentVersion: Version | undefined; reloadedFrom: Version | undefined; version: Version; error: string; loading: boolean;
}): ConflictView {
  if (sentVersion === undefined) return { kind: 'none' };
  if (reloadedFrom !== undefined && version !== reloadedFrom && !loading) return { kind: 'reloaded' };
  if (!error) return { kind: 'none' };
  return { kind: isOutdatedError(error) && version === sentVersion ? 'conflict' : 'error', message: error };
}

/**
 * Follows a form or dialog whose change is refused because somebody else saved first, so the person can load the new state
 * without losing what they typed. Call `start` right before sending. Errors from before that do not belong to it.
 */
export function useVersionConflict(version: Version, error: string, source: Pick<ServerData<unknown>, 'loading' | 'error' | 'reload'>) {
  const [sentVersion, setSentVersion] = useState<Version>();
  const [reloadedFrom, setReloadedFrom] = useState<Version>();
  const view = readVersionConflict({ sentVersion, reloadedFrom, version, error, loading: source.loading });

  function follow(next: Version | undefined) {
    setSentVersion(next);
    setReloadedFrom(undefined);
  }

  return {
    view,
    /** What was refused for another reason. */
    refusal: view.kind === 'error' ? view.message : '',
    loading: source.loading,
    loadError: source.error,
    start: () => follow(version),
    clear: () => follow(undefined),
    reload: () => {
      setReloadedFrom(version);
      source.reload();
    },
  };
}

export type VersionConflict = ReturnType<typeof useVersionConflict>;
