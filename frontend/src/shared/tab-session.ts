const assignmentKey = 'fms.assignment';
const returnKey = 'fms.return';
const expiredEvent = 'fms:session-expired';

/** Session storage belongs to one tab and survives a reload. It can be blocked, and then the tab works without it. */
function read(key: string): string | null {
  try {
    return window.sessionStorage.getItem(key);
  } catch {
    return null;
  }
}

function write(key: string, value: string | null) {
  try {
    if (value === null) window.sessionStorage.removeItem(key);
    else window.sessionStorage.setItem(key, value);
  } catch {
    // Nothing is remembered in this tab.
  }
}

/** The role this tab works in. Another tab may work in another role of the same person. */
export function rememberAssignment(id: string | null) {
  write(assignmentKey, id);
}

export function assignmentHeader(): Record<string, string> {
  const id = read(assignmentKey);
  return id === null ? {} : { 'X-FMS-Assignment': id };
}

/** A link cannot send a header, so a file names the role in its address. */
export function withAssignment(address: string): string {
  const id = read(assignmentKey);
  return id === null ? address : `${address}${address.includes('?') ? '&' : '?'}assignment=${encodeURIComponent(id)}`;
}

/** Keeps the page that was asked for before the sign-in, also while Google has the tab. */
export function rememberReturnAddress(address: string) {
  if (/^\/(?:login)?(?:[?#]|$)/.test(address)) return;
  write(returnKey, address);
}

/** Can be read once. Only an address inside this site is given back. */
export function takeReturnAddress(): string | null {
  const address = read(returnKey);
  write(returnKey, null);
  return address !== null && /^\/[^/\\]/.test(address) ? address : null;
}

export function reportExpiredSession() {
  if (typeof window !== 'undefined') window.dispatchEvent(new Event(expiredEvent));
}

export function onExpiredSession(listener: () => void): () => void {
  window.addEventListener(expiredEvent, listener);
  return () => window.removeEventListener(expiredEvent, listener);
}
