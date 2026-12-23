import type { ReactNode } from 'react';

const paths: Record<string, ReactNode> = {
  building: <><path d="m3 9 9-5 9 5M4 20h16M6 10v7m4-7v7m4-7v7m4-7v7"/><path d="M12 4V2"/></>,
  search: <><circle cx="10.5" cy="10.5" r="5.5"/><path d="m15 15 4.5 4.5"/></>,
  plus: <path d="M12 5v14M5 12h14"/>,
  person: <><circle cx="12" cy="8" r="3.5"/><path d="M5 20v-1a4.5 4.5 0 0 1 4.5-4.5h5a4.5 4.5 0 0 1 4.5 4.5v1"/></>,
  chart: <path d="M4 4v16h16M8 16v-4m4 4V8m4 8v-6"/>,
  graduation: <><path d="m2 9 10-5 10 5-10 5L2 9Zm4 2v5c4 3 8 3 12 0v-5m4-2v6"/></>,
  external: <><path d="M13 5h6v6M19 5l-9 9"/><path d="M19 13v5a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5"/></>,
  arrow: <path d="M4.5 12h14m-5-5 5 5-5 5"/>,
  shield: <><path d="M12 22s7-3.4 7-10V6l-7-3-7 3v6c0 6.6 7 10 7 10Z"/><path d="m9 12 2 2 4-4"/></>,
  lock: <><rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 1 1 8 0v3m-4 5v2"/></>,
  help: <><circle cx="12" cy="12" r="9"/><path d="M9.1 9a2.9 2.9 0 0 1 5.8.3c0 1.7-2.9 2.2-2.9 4m0 3h.01"/></>,
  dashboard: <><rect x="3.5" y="3.5" width="17" height="17" rx="2"/><path d="M3.5 9h17m-10 0v11.5"/></>,
  bell: <><path d="M18 8a6 6 0 1 0-12 0c0 6-2.5 6-2.5 8h17c0-2-2.5-2-2.5-8M10 20h4"/></>,
  approvals: <><path d="M13.5 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9.5L13.5 3Z"/><path d="M13 3v7h7M8 15l2 2 4-4"/></>,
  file: <><path d="M13.5 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9.5L13.5 3Z"/><path d="M13 3v7h7M8 14h8m-8 3h6"/></>,
  refresh: <><path d="M20 5v5h-5M4 19v-5h5"/><path d="M4.6 9a8 8 0 0 1 13.2-3.1L20 10M4 14l2.2 4.1A8 8 0 0 0 19.4 15"/></>,
  alert: <><path d="M10.3 4.6 3 17.3A1.8 1.8 0 0 0 4.6 20h14.8a1.8 1.8 0 0 0 1.6-2.7L13.7 4.6a2 2 0 0 0-3.4 0Z"/><path d="M12 9v4m0 3h.01"/></>,
  clock: <><circle cx="12" cy="12" r="8.5"/><path d="M12 7v5l3 2"/></>,
  check: <path d="m5 12 4 4L19 6"/>,
  chevron: <path d="m9 6 6 6-6 6"/>,
  close: <path d="m6 6 12 12M18 6 6 18"/>,
  download: <><path d="M12 4v11m-4-4 4 4 4-4M4 16v4h16v-4"/></>,
  exit: <><path d="M10 4H5a1 1 0 0 0-1 1v14a1 1 0 0 0 1 1h5m3-12 4 4-4 4m-5-4h12"/></>,
};

export function Icon({ name, size = 20 }: { name: keyof typeof paths; size?: number }) {
  return <svg aria-hidden="true" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.65" strokeLinecap="round" strokeLinejoin="round">{paths[name]}</svg>;
}
