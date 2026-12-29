'use client';

// The way in, on a page that is for the people inside: someone not signed in
// signs in or makes an account, and someone who has an account but never
// entered an invitation enters it.

import { useRouter } from 'next/navigation';
import { type ReactNode, useState } from 'react';
import { send } from '../api';
import { Door as Way } from '../../design/components/index.js';
import { BY_INVITATION, type Mine, codeIn, createPath, refused, signInPath } from '../membership';

/** `mine` is null for someone not signed in, and `path` the page they are on, which is where they come back to. With no line of its own, the door says how people get in. */
export function Door({ mine, path, title, children }: { mine: Mine | null; path: string; title: ReactNode; children?: ReactNode }) {
  const router = useRouter();
  const [problem, setProblem] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  if (!mine) return <Way title={title} signInHref={signInPath(path)} signUpHref={createPath(path)}>{children ?? BY_INVITATION}</Way>;

  const { state } = mine;
  async function enter(typed: string): Promise<void> {
    const code = codeIn(typed);
    if (!code) return setProblem(refused(400));
    setBusy(true);
    setProblem(null);
    let status = await send('/api/membership/invitation', { code });
    // Someone who was sent a code before invitations were the only way in may still enter it here.
    if (status === 400 && state === 'code') status = await send('/api/membership/code', { code });
    // Someone who has entered one already is in, whatever they typed. The page is drawn again from what the server now says.
    if (status === null || status === 409) return router.refresh();
    setProblem(refused(status));
    setBusy(false);
  }
  return <Way unfinished onCode={(typed) => void enter(typed)} problem={problem} busy={busy}>{BY_INVITATION}</Way>;
}
