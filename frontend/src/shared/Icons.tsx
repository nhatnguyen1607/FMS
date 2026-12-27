import type { ReactNode } from 'react';

const paths = {
  dashboard: <><rect x="3.5" y="3.5" width="7" height="7" rx="1.5"/><rect x="13.5" y="3.5" width="7" height="7" rx="1.5"/><rect x="3.5" y="13.5" width="7" height="7" rx="1.5"/><rect x="13.5" y="13.5" width="7" height="7" rx="1.5"/></>,
  building: <><path d="m3 9 9-5 9 5M4 20h16M6 10v7m4-7v7m4-7v7m4-7v7"/><path d="M12 4V2"/></>,
  branches: <><rect x="9" y="3" width="6" height="5" rx="1"/><rect x="3" y="16" width="6" height="5" rx="1"/><rect x="15" y="16" width="6" height="5" rx="1"/><path d="M12 8v4M6 16v-4h12v4"/></>,
  search: <><circle cx="10.5" cy="10.5" r="5.5"/><path d="m15 15 4.5 4.5"/></>,
  person: <><circle cx="12" cy="8" r="3.5"/><path d="M5 20v-1a4.5 4.5 0 0 1 4.5-4.5h5a4.5 4.5 0 0 1 4.5 4.5v1"/></>,
  people: <><circle cx="9" cy="8" r="3.2"/><path d="M3 20v-1a4.5 4.5 0 0 1 4.5-4.5h3A4.5 4.5 0 0 1 15 19v1"/><path d="M15.5 5a3.2 3.2 0 0 1 0 6M17.5 14.7A4.5 4.5 0 0 1 21 19v1"/></>,
  card: <><rect x="3" y="5" width="18" height="14" rx="2"/><circle cx="8.5" cy="10.5" r="2"/><path d="M5.5 16a3 3 0 0 1 6 0M14.5 10h3.5M14.5 14h3.5"/></>,
  research: <><path d="M10 3v6L4.7 18a2 2 0 0 0 1.7 3h11.2a2 2 0 0 0 1.7-3L14 9V3M8.5 3h7M7.5 15h9"/></>,
  education: <><path d="m2.5 9.5 9.5-4.5 9.5 4.5L12 14 2.5 9.5Z"/><path d="M6.5 11.5V16c1.6 1.6 3.4 2.3 5.5 2.3s3.9-.7 5.5-2.3v-4.5M21.5 9.5V15"/></>,
  certificate: <><circle cx="12" cy="9" r="5.5"/><path d="m8.5 13.5-1.3 7L12 18l4.8 2.5-1.3-7M10 9l1.5 1.5L14.2 7.8"/></>,
  calendar: <><rect x="3.5" y="5" width="17" height="15.5" rx="2"/><path d="M3.5 10h17M8 3v4m8-4v4M8 14h.01M12 14h.01M16 14h.01M8 17h.01M12 17h.01"/></>,
  clock: <><circle cx="12" cy="12" r="8.5"/><path d="M12 7v5l3.5 2"/></>,
  timer: <><circle cx="12" cy="13.5" r="7"/><path d="M12 10v3.5l2 1.5M9.5 3h5M12 3v3.5"/></>,
  sliders: <><path d="M4 7h9m5 0h2M4 17h3m5 0h8"/><circle cx="15.5" cy="7" r="2.5"/><circle cx="9.5" cy="17" r="2.5"/></>,
  council: <><circle cx="12" cy="6" r="2.5"/><circle cx="5" cy="8.5" r="2"/><circle cx="19" cy="8.5" r="2"/><path d="M8 14v-.5A2.5 2.5 0 0 1 10.5 11h3a2.5 2.5 0 0 1 2.5 2.5v.5M2.5 14a2.5 2.5 0 0 1 3-1.5M21.5 14a2.5 2.5 0 0 0-3-1.5M2.5 16.5h19M5 16.5V21M19 16.5V21"/></>,
  book: <><path d="M12 6.5C10 5 7.5 4.5 4 4.5v14c3.5 0 6 .5 8 2 2-1.5 4.5-2 8-2v-14c-3.5 0-6 .5-8 2ZM12 6.5v14"/></>,
  layers: <><path d="m12 3.5 8.5 4.5-8.5 4.5L3.5 8 12 3.5Z"/><path d="m3.5 12 8.5 4.5 8.5-4.5M3.5 16l8.5 4.5 8.5-4.5"/></>,
  checklist: <><rect x="4.5" y="4" width="15" height="17" rx="2"/><path d="M9 2.5h6V6H9zM8 11.5l1.3 1.3 2.2-2.4M8 16.5l1.3 1.3 2.2-2.4M14 12h2.5M14 17h2.5"/></>,
  document: <><path d="M6 3.5h8l4 4v13H6v-17Z"/><path d="M14 3.5v4h4M9 12h6M9 16h6"/></>,
  external: <><path d="M13 5h6v6M19 5l-9 9"/><path d="M19 13v5a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5"/></>,
  shield: <><path d="M12 22s7-3.4 7-10V6l-7-3-7 3v6c0 6.6 7 10 7 10Z"/><path d="m9 12 2 2 4-4"/></>,
  help: <><circle cx="12" cy="12" r="9"/><path d="M9.1 9a2.9 2.9 0 0 1 5.8.3c0 1.7-2.9 2.2-2.9 4m0 3h.01"/></>,
  alert: <><path d="M10.3 4.6 3 17.3A1.8 1.8 0 0 0 4.6 20h14.8a1.8 1.8 0 0 0 1.6-2.7L13.7 4.6a2 2 0 0 0-3.4 0Z"/><path d="M12 9v4m0 3h.01"/></>,
  check: <path d="m5 12 4 4L19 6"/>,
  cross: <path d="M6 6l12 12M18 6 6 18"/>,
  chevron: <path d="m6 9 6 6 6-6"/>,
  menu: <path d="M4 7h16M4 12h16M4 17h16"/>,
  exit: <><path d="M10 4H5a1 1 0 0 0-1 1v14a1 1 0 0 0 1 1h5m3-12 4 4-4 4m-5-4h12"/></>,
  bell: <><path d="M18 8a6 6 0 1 0-12 0c0 7-3 9-3 9h18s-3-2-3-9"/><path d="M13.7 21a2 2 0 0 1-3.4 0"/></>,
  history: <><path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5"/><path d="M12 7v5l3 2"/></>,
  download: <><path d="M12 3v12m0 0-4-4m4 4 4-4"/><path d="M4 17v2a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-2"/></>,
} satisfies Record<string, ReactNode>;

export type IconName = keyof typeof paths;

export function Icon({ name, size = 20 }: { name: IconName; size?: number }) {
  return <svg aria-hidden="true" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.65" strokeLinecap="round" strokeLinejoin="round">{paths[name]}</svg>;
}
