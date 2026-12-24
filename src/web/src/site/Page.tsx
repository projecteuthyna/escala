// What every page shares: the frame around the apps, and the foot.

import Link from 'next/link';
import type { ReactNode } from 'react';
import type { Me } from '../api';
import { Frame } from './Frame';

/**
 * A page: the frame, the page's own part, and the address. `plain` is a page
 * that stands by itself, under the word mark alone. `fill` leaves the address
 * out, for a page that takes the whole window and scrolls inside itself.
 */
export function Page({ me = null, plain = false, fill = false, children }: { me?: Me | null; plain?: boolean; fill?: boolean; children: ReactNode }) {
  const foot = fill ? null : (
    <footer className="foot">
      <span className="es-value--small">1920 Fourth Avenue · Seattle</span>
    </footer>
  );
  if (plain) {
    return (
      <>
        <header className="masthead">
          <Link href="/" prefetch={false} aria-label="Inside Escala, home"><img src="/assets/brand/wordmark-small-ink.svg" alt="Inside Escala" width={102} height={34} /></Link>
        </header>
        {children}
        {foot}
      </>
    );
  }
  return <Frame me={me}>{children}{foot}</Frame>;
}

/** The scrollwork above or below a centred page. */
export function Scrollwork({ at }: { at: 'top' | 'bottom' }) {
  return <img src={`/assets/brand/ornament-${at}-ink.png`} alt="" width={260} height={97} />;
}
