// What every page shares: the masthead and the foot.

import Link from 'next/link';
import type { ReactNode } from 'react';
import type { Me } from '../api';
import { Account } from './Account';
import { Nav } from './Nav';

/**
 * A page: the word mark, the page's own part, and the address. `plain` leaves
 * the navigation and the account out. `fill` leaves the address out, for a
 * page that takes the whole window and scrolls inside itself.
 */
export function Page({ me = null, plain = false, fill = false, children }: { me?: Me | null; plain?: boolean; fill?: boolean; children: ReactNode }) {
  return (
    <>
      <header className="masthead">
        <div className="masthead-in">
          <Link href="/" prefetch={false} aria-label="Inside Escala, home"><img src="/assets/brand/wordmark-ink.svg" alt="Inside Escala" width={102} height={34} /></Link>
          {plain ? null : <><Nav me={me} /><Account me={me} /></>}
        </div>
      </header>
      {children}
      {fill ? null : (
        <footer className="foot">
          <span className="es-value--small">1920 Fourth Avenue · Seattle</span>
        </footer>
      )}
    </>
  );
}

/** The scrollwork above or below a centred page. */
export function Scrollwork({ at }: { at: 'top' | 'bottom' }) {
  return <img src={`/assets/brand/ornament-${at}-ink.png`} alt="" width={260} height={97} />;
}
