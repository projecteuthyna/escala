'use client';

// What the results pages share: a button that waits, and the lists.

import { type ReactNode, useState } from 'react';
import { Button } from '../../design/components/index.js';

// Times are the building's, wherever the page is drawn or read.
const zone = 'America/Los_Angeles';
export const day = (date: string): string =>
  new Date(`${date}T12:00:00Z`).toLocaleDateString('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' });
export const moment = (at: string): string =>
  new Date(at).toLocaleString('en-US', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit', timeZone: zone });
export const dayOf = (at: string): string =>
  new Date(at).toLocaleDateString('en-US', { month: 'long', day: 'numeric', timeZone: zone });
export const count = (n: number, one: string, many: string): string => `${n} ${n === 1 ? one : many}`;

/** A button that does one thing on the server, and waits while it does. */
export function Act({ variant, children, act }: { variant: 'quiet' | 'secondary' | 'danger'; children: ReactNode; act: () => Promise<void> }) {
  const [busy, setBusy] = useState(false);
  return (
    <Button
      variant={variant} disabled={busy}
      onClick={() => {
        setBusy(true);
        void act().finally(() => setBusy(false));
      }}
    >{children}</Button>
  );
}

export function Said({ children }: { children: ReactNode[] }) {
  return <ul className="said">{children.length > 0 ? children : <li className="results-none">Nothing yet.</li>}</ul>;
}

export function Line({ label, text }: { label: string; text: string }) {
  return text ? <p className="said-line"><span className="said-label">{label}</span>{text}</p> : null;
}
