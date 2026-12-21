// What every page shares: the masthead and the foot.

import Link from 'next/link';
import type { ReactNode } from 'react';
import type { Me } from '../api';
import { Account } from './Account';

/** A page: the wordmark between its scrollwork, the page's own part, and the address. `plain` leaves the account out. */
export function Page({ me = null, plain = false, children }: { me?: Me | null; plain?: boolean; children: ReactNode }) {
  return (
    <>
      <header className="masthead">
        <div className="masthead-in">
          <Link href="/" prefetch={false} aria-label="Escala, home"><img src="/assets/brand/wordmark-flanked-ink.png" alt="Escala" width={227} height={40} /></Link>
          {plain ? null : <Account me={me} />}
        </div>
      </header>
      {children}
      <footer className="foot">
        <span className="es-value--small">1920 Fourth Avenue · Seattle</span>
      </footer>
    </>
  );
}

/** The scrollwork above or below a centred page. */
export function Scrollwork({ at }: { at: 'top' | 'bottom' }) {
  return <img src={`/assets/brand/ornament-${at}-ink.png`} alt="" width={260} height={97} />;
}
