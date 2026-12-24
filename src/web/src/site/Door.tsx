'use client';

// What someone signed in finds at an app that needs an invitation code, until
// they have entered one: a sentence that says so, and the place to enter it.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { send } from '../api';
import { Button, Field } from '../../design/components/index.js';
import type { Mine } from '../membership';
import { Scrollwork } from './Page';

/**
 * `feature` is the app's name as it ends the sentence: "Messages", "the
 * directory". Someone who was sent a code before invitations were the only
 * way in may still enter it here.
 */
export function Door({ mine, feature }: { mine: Mine; feature: string }) {
  const router = useRouter();
  const [code, setCode] = useState('');
  const [problem, setProblem] = useState('');
  const [busy, setBusy] = useState(false);

  async function enter(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (!code.trim() || busy) return;
    setBusy(true);
    let status = await send('/api/membership/invitation', { code });
    if (status === 400 && mine.state === 'code') status = await send('/api/membership/code', { code });
    // Someone who has entered one already is in, whatever they typed. The page is drawn again from what the server now says.
    if (status === null || status === 409) return router.refresh();
    setProblem(status === 400 ? 'That code didn’t match. Check it and try again.'
      : status === 410 ? 'That code can’t be used anymore.'
        : status === 429 ? 'That’s too many tries. Try again later.'
          : 'Something went wrong. Try again in a moment.');
    setBusy(false);
  }

  return (
    <main className="welcome door">
      <Scrollwork at="top" />
      <div className="welcome-text">
        <h1>You need an Inside Escala invitation code to use {feature}.</h1>
        <form className="door-code" onSubmit={(event) => void enter(event)}>
          <Field code autoFocus autoComplete="off" maxLength={12} aria-label="Invitation code" value={code} onChange={(event) => { setCode(event.target.value); setProblem(''); }} />
          <Button type="submit" size="lg" disabled={busy || !code.trim()}>Continue</Button>
          {problem ? <p className="box-failed" role="alert">{problem}</p> : null}
        </form>
      </div>
      <Scrollwork at="bottom" />
    </main>
  );
}
