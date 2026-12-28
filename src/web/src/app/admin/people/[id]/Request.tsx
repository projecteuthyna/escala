'use client';

// Someone's request to become a member, and what can be done about it: asked,
// or with a code made and not yet entered.

import Link from 'next/link';
import { type ReactNode, useState } from 'react';
import { type Asking, type Waiting, longDay, spaced } from '../../../../membership';
import { Button, Facts, Field } from '../../../../../design/components/index.js';
import { Act, dayOf, moment } from '../../../../site/results';

/** One thing that can be done about a request: what is true, and the button for it. */
function Outcome({ when, then, children }: { when: string; then?: string; children: ReactNode }) {
  return (
    <div className="kept-outcome">
      <div><p className="kept-when">{when}</p>{then ? <p className="es-value--small">{then}</p> : null}</div>
      {children}
    </div>
  );
}

/** A request, and what can be done about it. */
export function Request({ asked, act, onLetter }: { asked: Asking; act: (path: string, body?: unknown) => Promise<void>; onLetter: () => Promise<void> }) {
  const [to, setTo] = useState('');
  return (
    <article className="kept-sheet" aria-label={asked.name}>
      <header>
        <h3>Asking to join</h3>
        <p className="es-value--small">Asked {moment(asked.askedAt)}</p>
      </header>
      <Facts
        className="kept-facts"
        facts={[
          { label: 'Chose', value: asked.way === 'email' ? 'Confirm by email' : 'Code at the front desk' },
          { label: 'Wrote', value: asked.wrote },
        ]}
      />
      {asked.way === 'email' ? (
        <>
          <Outcome when={`On BuildingLink, they share ${asked.email || 'the address they signed in with'}`} then="Membership starts now, with no code.">
            <Act variant="secondary" act={() => act(`${asked.id}/confirm`)}>Confirm</Act>
          </Outcome>
          <Outcome when="On BuildingLink, they share a different email" then="Makes a code for you to send to that address.">
            <form
              className="kept-to"
              onSubmit={(event) => {
                event.preventDefault();
                if (to.trim()) void act(`${asked.id}/code`, { to });
              }}
            >
              <Field type="email" required placeholder="Email from BuildingLink" aria-label="Email from BuildingLink" value={to} onChange={(event) => setTo(event.target.value)} />
              <Button type="submit" variant="secondary">Make a code</Button>
            </form>
          </Outcome>
          <Outcome when="They don’t share an email on BuildingLink" then="They can choose the front desk instead.">
            <Act variant="secondary" act={() => act(`${asked.id}/send-back`)}>Send back</Act>
          </Outcome>
        </>
      ) : (
        <Outcome when="Leave a code at the front desk" then={`A letter addressed to “${asked.wrote}”.`}>
          <Act variant="secondary" act={onLetter}>Make the letter</Act>
        </Outcome>
      )}
      <Outcome when="This isn’t a neighbor">
        <Act variant="quiet" act={() => act(`${asked.id}/decline`)}>Decline</Act>
      </Outcome>
    </article>
  );
}

/** A code that is made and not yet entered. */
export function OutstandingCode({ waiting, act }: { waiting: Waiting; act: (path: string, body?: unknown, ask?: string) => Promise<void> }) {
  const desk = waiting.way === 'desk';
  return (
    <article className="kept-sheet" aria-label={waiting.name}>
      <header>
        <h3>Waiting on a code</h3>
        <p className="es-value--small">Expires {longDay(waiting.expiresOn)}</p>
      </header>
      <Facts
        className="kept-facts"
        facts={[
          { label: 'Code', value: <span className="kept-code">{spaced(waiting.code)}</span> },
          desk
            ? { label: 'At the desk', value: waiting.readyAt ? `Since ${dayOf(waiting.readyAt)}, for “${waiting.wrote}”` : `Not yet. For “${waiting.wrote}”` }
            : { label: 'Send it to', value: waiting.codeTo },
        ]}
      />
      {desk ? <Outcome when="The letter for the envelope"><Link href={`/admin/letter/${waiting.id}`} prefetch={false}>Open the letter</Link></Outcome> : null}
      {desk && !waiting.readyAt ? (
        <Outcome when="The envelope is at the front desk" then="The code can be entered from then on.">
          <Act variant="secondary" act={() => act(`${waiting.id}/left`)}>Mark as left</Act>
        </Outcome>
      ) : null}
      <Outcome when="This isn’t a neighbor">
        <Act variant="quiet" act={() => act(`${waiting.id}/decline`, undefined, `Decline ${waiting.name}’s request?`)}>Decline</Act>
      </Outcome>
    </article>
  );
}
