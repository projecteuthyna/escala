import * as React from 'react';

// The building's glyphs, transcribed from Lucide (ISC). Stroke 2, currentColor.
function Glyph({ size = 24, className = '', children, ...rest }) {
  return (
    <svg className={className} viewBox="0 0 24 24" width={size} height={size} fill="none"
         stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"
         aria-hidden="true" focusable="false" {...rest}>{children}</svg>
  );
}

export function IconArrowRight(p) { return <Glyph {...p}><path d="M5 12h14" /><path d="m12 5 7 7-7 7" /></Glyph>; }
export function IconArrowUp(p) { return <Glyph {...p}><path d="m5 12 7-7 7 7" /><path d="M12 19V5" /></Glyph>; }
export function IconBell(p) { return <Glyph {...p}><path d="M10.268 21a2 2 0 0 0 3.464 0" /><path d="M3.262 15.326A1 1 0 0 0 4 17h16a1 1 0 0 0 .74-1.673C19.41 13.956 18 12.499 18 8A6 6 0 0 0 6 8c0 4.499-1.411 5.956-2.738 7.326" /></Glyph>; }
export function IconBookOpen(p) { return <Glyph {...p}><path d="M12 7v14" /><path d="M3 18a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h5a4 4 0 0 1 4 4 4 4 0 0 1 4-4h5a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1h-6a3 3 0 0 0-3 3 3 3 0 0 0-3-3z" /></Glyph>; }
export function IconCalendar(p) { return <Glyph {...p}><path d="M8 2v3" /><path d="M16 2v3" /><rect x="3" y="3" width="18" height="18" rx="2" /><path d="M3 9h18" /></Glyph>; }
export function IconCar(p) { return <Glyph {...p}><path d="M19 17h2c.6 0 1-.4 1-1v-3c0-.9-.7-1.7-1.5-1.9C18.7 10.6 16 10 16 10s-1.3-1.4-2.2-2.3c-.5-.4-1.1-.7-1.8-.7H5c-.6 0-1.1.4-1.4.9l-1.4 2.9A3.7 3.7 0 0 0 2 12v4c0 .6.4 1 1 1h2" /><circle cx="7" cy="17" r="2" /><path d="M9 17h6" /><circle cx="17" cy="17" r="2" /></Glyph>; }
export function IconCheck(p) { return <Glyph {...p}><path d="M20 6 9 17l-5-5" /></Glyph>; }
export function IconChevronDown(p) { return <Glyph {...p}><path d="m6 9 6 6 6-6" /></Glyph>; }
export function IconChevronLeft(p) { return <Glyph {...p}><path d="m15 18-6-6 6-6" /></Glyph>; }
export function IconChevronRight(p) { return <Glyph {...p}><path d="m9 18 6-6-6-6" /></Glyph>; }
export function IconClock(p) { return <Glyph {...p}><circle cx="12" cy="12" r="10" /><path d="M12 6v6l4 2" /></Glyph>; }
export function IconConciergeBell(p) { return <Glyph {...p}><path d="M3 20a1 1 0 0 1-1-1v-1a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v1a1 1 0 0 1-1 1Z" /><path d="M20 16a8 8 0 1 0-16 0" /><path d="M12 4v4" /><path d="M10 4h4" /></Glyph>; }
export function IconInfo(p) { return <Glyph {...p}><circle cx="12" cy="12" r="10" /><path d="M12 16v-4" /><path d="M12 8h.01" /></Glyph>; }
export function IconKey(p) { return <Glyph {...p}><path d="m15.5 7.5 2.3 2.3a1 1 0 0 0 1.4 0l2.1-2.1a1 1 0 0 0 0-1.4L19 4" /><path d="m21 2-9.6 9.6" /><circle cx="7.5" cy="15.5" r="5.5" /></Glyph>; }
export function IconLandmark(p) { return <Glyph {...p}><path d="M3 22h18" /><path d="M6 18v-7" /><path d="M10 18v-7" /><path d="M14 18v-7" /><path d="M18 18v-7" /><path d="m12 2 8 5H4z" /></Glyph>; }
export function IconListChecks(p) { return <Glyph {...p}><path d="m3 17 2 2 4-4" /><path d="m3 7 2 2 4-4" /><path d="M13 6h8" /><path d="M13 12h8" /><path d="M13 18h8" /></Glyph>; }
export function IconMail(p) { return <Glyph {...p}><rect x="2" y="4" width="20" height="16" rx="2" /><path d="m22 7-8.97 5.7a1.94 1.94 0 0 1-2.06 0L2 7" /></Glyph>; }
export function IconMessageCircle(p) { return <Glyph {...p}><path d="M7.9 20A9 9 0 1 0 4 16.1L2 22Z" /></Glyph>; }
export function IconNewspaper(p) { return <Glyph {...p}><path d="M4 22h16a2 2 0 0 0 2-2V4a2 2 0 0 0-2-2H8a2 2 0 0 0-2 2v16a2 2 0 0 1-2 2Zm0 0a2 2 0 0 1-2-2v-9c0-1.1.9-2 2-2h2" /><path d="M18 14h-8" /><path d="M15 18h-5" /><path d="M10 6h8v4h-8V6Z" /></Glyph>; }
export function IconPackage(p) { return <Glyph {...p}><path d="m7.5 4.27 9 5.15" /><path d="M21 8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16Z" /><path d="m3.3 7 8.7 5 8.7-5" /><path d="M12 22V12" /></Glyph>; }
export function IconPhone(p) { return <Glyph {...p}><path d="M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6 19.79 19.79 0 0 1-3.07-8.67A2 2 0 0 1 4.11 2h3a2 2 0 0 1 2 1.72 12.84 12.84 0 0 0 .7 2.81 2 2 0 0 1-.45 2.11L8.09 9.91a16 16 0 0 0 6 6l1.27-1.27a2 2 0 0 1 2.11-.45 12.84 12.84 0 0 0 2.81.7A2 2 0 0 1 22 16.92z" /></Glyph>; }
export function IconPlus(p) { return <Glyph {...p}><path d="M5 12h14" /><path d="M12 5v14" /></Glyph>; }
export function IconSearch(p) { return <Glyph {...p}><circle cx="11" cy="11" r="8" /><path d="m21 21-4.3-4.3" /></Glyph>; }
export function IconTriangleAlert(p) { return <Glyph {...p}><path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3" /><path d="M12 9v4" /><path d="M12 17h.01" /></Glyph>; }
export function IconUser(p) { return <Glyph {...p}><path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2" /><circle cx="12" cy="7" r="4" /></Glyph>; }
export function IconUsers(p) { return <Glyph {...p}><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M22 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" /></Glyph>; }
export function IconWine(p) { return <Glyph {...p}><path d="M8 22h8" /><path d="M7 10h10" /><path d="M12 15v7" /><path d="M12 15a5 5 0 0 0 5-5c0-2-.5-4-2-8H9c-1.5 4-2 6-2 8a5 5 0 0 0 5 5Z" /></Glyph>; }
export function IconWrench(p) { return <Glyph {...p}><path d="M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z" /></Glyph>; }
export function IconX(p) { return <Glyph {...p}><path d="M18 6 6 18" /><path d="m6 6 12 12" /></Glyph>; }
