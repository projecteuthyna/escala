// A page that stands on its own on the way in: a card between two pieces of the
// scrollwork, on the building's cobalt, with nothing else to press.

import type { ReactNode } from 'react';
import { Button, Scrollwork } from '../../design/components/index.js';

/** `foot` is the lower scrollwork, left out of a card that has things to fill in. `within` is a card inside the frame, which has the word mark already. */
export function Invitation({ foot = true, within = false, children }: { foot?: boolean; within?: boolean; children: ReactNode }) {
  return (
    <div className={within ? 'in in-within' : 'in'}>
      {within ? null : <img className="in-mark" src="/assets/brand/wordmark-small-reverse.svg" alt="Inside Escala" width={120} height={40} />}
      <main className="in-card">
        <Scrollwork part="top" tone="cobalt" width={240} />
        {children}
        {foot ? <Scrollwork className="in-foot" part="bottom" tone="cobalt" width={240} /> : null}
      </main>
    </div>
  );
}

/** The quiet way in for someone who has an account. */
export function HaveAnAccount({ href }: { href: string }) {
  return <p className="in-aside">Already have an account? <Button variant="link" href={href}>Sign in</Button></p>;
}
