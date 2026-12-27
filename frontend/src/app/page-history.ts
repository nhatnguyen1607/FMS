let position = 0;

function readPosition(): number | null {
  const saved = (window.history.state as { position?: unknown } | null)?.position;
  return typeof saved === 'number' ? saved : null;
}

export function isAtCurrentPosition(): boolean {
  return readPosition() === position;
}

/** Numbers the page that was loaded, so a refused step back or forward can be undone. */
export function startPageHistory() {
  position = readPosition() ?? window.history.length - 1;
  window.history.replaceState({ ...window.history.state, position }, '');
}

export function pushPage(tab: string | null, address: string) {
  position += 1;
  window.history.pushState({ tab, position }, '', address);
}

export function replacePage(address: string, tab: string | null = null) {
  window.history.replaceState({ tab, position }, '', address);
}

/** Call when the browser moved and the app follows. A page without a number is new, such as a jump to an anchor. */
export function acceptMove() {
  const reached = readPosition();
  position = reached ?? position + 1;
  if (reached === null) window.history.replaceState({ ...window.history.state, position }, '');
}

/** Call when the browser moved but the person stays. Returns to the page they were on and keeps the order of the others. */
export function undoMove(tab: string | null, address: string) {
  const steps = position - (readPosition() ?? position);
  if (steps === 0) pushPage(tab, address);
  else window.history.go(steps);
}
