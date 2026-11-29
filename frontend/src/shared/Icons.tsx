import type { ReactNode } from 'react';

const paths: Record<string, ReactNode> = {
  external: <><path d="M13 5h6v6M19 5l-9 9"/><path d="M19 13v5a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5"/></>,
  arrow: <path d="M4.5 12h14m-5-5 5 5-5 5"/>,
  shield: <><path d="M12 22s7-3.4 7-10V6l-7-3-7 3v6c0 6.6 7 10 7 10Z"/><path d="m9 12 2 2 4-4"/></>,
  lock: <><rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 1 1 8 0v3m-4 5v2"/></>,
  help: <><circle cx="12" cy="12" r="9"/><path d="M9.1 9a2.9 2.9 0 0 1 5.8.3c0 1.7-2.9 2.2-2.9 4m0 3h.01"/></>,
};

export function Icon({ name, size = 20 }: { name: keyof typeof paths; size?: number }) {
  return <svg aria-hidden="true" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.65" strokeLinecap="round" strokeLinejoin="round">{paths[name]}</svg>;
}
