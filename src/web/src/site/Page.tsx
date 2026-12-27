// What every page shares: the frame around the apps, and the foot, which leads
// to the pages about the site itself.

import Link from 'next/link';
import type { ReactNode } from 'react';
import type { Me } from '../api';
import { OURS, ourHref } from '../ours';
import { Frame } from './Frame';

/**
 * A page: the frame, the page's own part, and the foot. `plain` is a page
 * that stands by itself, under the word mark alone. `fill` leaves the foot
 * out, for a page that takes the whole window and scrolls inside itself.
 */
export function Page({ me = null, plain = false, fill = false, children }: { me?: Me | null; plain?: boolean; fill?: boolean; children: ReactNode }) {
  const foot = fill ? null : (
    <footer className="foot">
      <nav className="foot-links" aria-label="About the site">
        {OURS.map((each) => <Link key={each.slug} href={ourHref(each.slug)} prefetch={false}>{each.name}</Link>)}
      </nav>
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
