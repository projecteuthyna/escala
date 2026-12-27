// What a profile is made of: one's own, a neighbor's and a room's alike.

import type { ReactNode } from 'react';
import { Avatar } from '../../design/components/index.js';
import { hueOf, initials } from '../messages';

function Glyph({ children }: { children: ReactNode }) {
  return <svg viewBox="0 0 24 24" width={22} height={22} fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>;
}
/** Glyphs the design system doesn't have, from the same set as its own. */
export const DoorGlyph = () => <Glyph><path d="M18 21V4a1 1 0 0 0-1-1H7a1 1 0 0 0-1 1v17" /><path d="M3 21h18" /><path d="M14 12v.01" /></Glyph>;
export const TrashGlyph = () => <Glyph><path d="M3 6h18" /><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6" /><path d="M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" /></Glyph>;
export const MoreGlyph = () => <Glyph><circle cx="5" cy="12" r="1" /><circle cx="12" cy="12" r="1" /><circle cx="19" cy="12" r="1" /></Glyph>;

/** The band across the top, with the building's scrollwork. */
export const Cover = () => <div className="pf-cover"><span className="es-scrollwork__top" aria-hidden="true" /></div>;

/** The avatar over the band's edge, and what can be done here across from it. */
export function ProfileTop({ id, name, room = false, children }: { id: string; name: string; room?: boolean; children?: ReactNode }) {
  return (
    <div className="pf-top">
      {room
        ? <Avatar name={name} hue={hueOf(id)} shape="tile" size="lg" className="pf-av pf-tile" />
        : <Avatar name={name} mark={initials(name)} hue={hueOf(id)} size="lg" className="pf-av" />}
      <div className="pf-acts">{children}</div>
    </div>
  );
}
