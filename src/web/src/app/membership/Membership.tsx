'use client';

// The membership, for whoever keeps it: who is asking and what each one
// chose, who is waiting on a code, who the members are, and what has ended.

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { type ReactNode, useCallback, useState } from 'react';
import { read, send } from '../../api';
import { Button } from '../../../design/components/index.js';
import { type Asking, type Kept, longDay, spaced } from '../../membership';
import { Act, count, dayOf, moment } from '../../site/results';

type Tab = 'asking' | 'waiting' | 'members' | 'closed';
const OVER = { 'no-email': 'Sent back: no email on BuildingLink', declined: 'Declined', ended: 'Membership ended' };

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
function Request({ asked, act, onLetter }: { asked: Asking; act: (path: string, body?: unknown) => Promise<void>; onLetter: () => Promise<void> }) {
  const [to, setTo] = useState('');
  return (
    <article className="kept-sheet" aria-label={asked.name}>
      <header>
        <h2>{asked.name}</h2>
        <p className="es-value--small">Asked {moment(asked.askedAt)}</p>
      </header>
      <dl className="facts">
        <div><dt>Chose</dt><dd>{asked.way === 'email' ? 'Confirm by email' : 'Code at the front desk'}</dd></div>
        <div><dt>Wrote</dt><dd>{asked.wrote}</dd></div>
        <div><dt>Signed in with</dt><dd>{asked.email || 'No email'}</dd></div>
      </dl>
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
              <input className="field-input" type="email" required placeholder="Email from BuildingLink" aria-label="Email from BuildingLink" value={to} onChange={(event) => setTo(event.target.value)} />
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

export function Membership({ arrived }: { arrived: Kept | null }) {
  const router = useRouter();
  const [kept, setKept] = useState<Kept | null>(arrived);
  const [tab, setTab] = useState<Tab>('asking');
  const [open, setOpen] = useState<string | null>(null);
  const reread = useCallback(async (): Promise<void> => setKept(await read<Kept>('/api/membership/kept')), []);

  /** Changes something on the server, then reads the membership again. */
  async function act(path: string, body?: unknown, ask?: string): Promise<void> {
    if (ask && !window.confirm(ask)) return;
    if ((await send(`/api/membership/kept/${path}`, body ?? {})) === null) await reread();
  }

  if (kept === null) {
    return <main className="kept"><h1 className="sv-display">Membership</h1><p className="sv-prose">The membership can’t be read right now.</p></main>;
  }
  const asked = kept.asking.find((a) => a.id === open) ?? kept.asking[0];
  const tabs: Array<[Tab, string, number]> = [
    ['asking', 'Asking', kept.asking.length], ['waiting', 'Waiting on a code', kept.waiting.length],
    ['members', 'Members', kept.members.length], ['closed', 'Ended', kept.closed.length],
  ];

  return (
    <main className="kept">
      <h1 className="sv-display">Membership</h1>

      {kept.changes.length > 0 ? (
        <section className="kept-changes" aria-labelledby="kept-changes">
          <h2 className="es-eyebrow" id="kept-changes">Changed</h2>
          <ul>
            {kept.changes.map((change) => (
              <li key={change.id}>
                <p>
                  <b>{change.what === 'name' ? change.became : change.name}</b>{' '}
                  {change.what === 'name' ? `changed their name from ${change.was}`
                    : change.was ? `changed their unit from ${change.was} to ${change.became || 'none'}` : `set their unit to ${change.became}`}
                  <span className="es-value--small"> · {moment(change.at)}</span>
                </p>
                <Act variant="quiet" act={() => act(`changes/${change.id}/seen`)}>Seen</Act>
              </li>
            ))}
          </ul>
        </section>
      ) : null}

      <div className="kept-tabs" role="tablist" aria-label="Membership">
        {tabs.map(([id, name, n]) => (
          <button key={id} type="button" role="tab" aria-selected={tab === id} onClick={() => setTab(id)}>{name} <span>{n}</span></button>
        ))}
      </div>

      {tab === 'asking' ? (
        kept.asking.length === 0 ? <p className="results-none">Nobody is asking.</p> : (
          <div className="kept-asking">
            <ul className="kept-list">
              {kept.asking.map((a) => (
                <li key={a.id}>
                  <button type="button" aria-current={a.id === asked?.id ? 'true' : undefined} onClick={() => setOpen(a.id)}>
                    <span><b>{a.name}</b><small>{a.way === 'email' ? 'By email' : 'Front desk'}</small></span>
                    <span className="es-value--small">{dayOf(a.askedAt)}</span>
                  </button>
                </li>
              ))}
            </ul>
            {asked ? (
              <Request
                key={asked.id} asked={asked} act={act}
                onLetter={async () => {
                  if ((await send(`/api/membership/kept/${asked.id}/code`, { to: '' })) === null) router.push(`/membership/letter/${asked.id}`);
                }}
              />
            ) : null}
          </div>
        )
      ) : null}

      {tab === 'waiting' ? (
        kept.waiting.length === 0 ? <p className="results-none">Nobody is waiting on a code.</p> : (
          <ul className="kept-rows">
            {kept.waiting.map((w) => (
              <li key={w.id}>
                <div>
                  <p><b>{w.name}</b> <span className="es-value--small">{w.email}</span></p>
                  <p className="es-value--small">
                    {w.way === 'email' ? `Send to ${w.codeTo}` : w.readyAt ? `At the front desk since ${dayOf(w.readyAt)}` : `For “${w.wrote}”, not at the desk yet`}
                    {' · '}expires {longDay(w.expiresOn)}
                  </p>
                </div>
                <p className="kept-code">{spaced(w.code)}</p>
                <div className="kept-acts">
                  {w.way === 'desk' ? <Link href={`/membership/letter/${w.id}`} prefetch={false}>Letter</Link> : null}
                  {w.way === 'desk' && !w.readyAt ? <Act variant="secondary" act={() => act(`${w.id}/left`)}>Mark as left at the desk</Act> : null}
                  <Act variant="quiet" act={() => act(`${w.id}/decline`, undefined, `Decline ${w.name}’s request?`)}>Decline</Act>
                </div>
              </li>
            ))}
          </ul>
        )
      ) : null}

      {tab === 'members' ? (
        kept.members.length === 0 ? <p className="results-none">There are no members yet.</p> : (
          <ul className="kept-rows">
            {kept.members.map((m) => (
              <li key={m.id}>
                <div>
                  <p><b>{m.name}</b> <span className="es-value--small">{m.email}</span></p>
                  <p className="es-value--small">
                    Member since {dayOf(m.memberAt)} · {m.listed ? 'Listed' : 'Not listed'}{m.unit ? ` · Unit ${m.unit}` : ''}
                  </p>
                </div>
                <div className="kept-acts">
                  <Act variant="quiet" act={() => act(`${m.id}/end`, undefined, `End ${m.name}’s membership?`)}>End membership</Act>
                </div>
              </li>
            ))}
          </ul>
        )
      ) : null}

      {tab === 'closed' ? (
        kept.closed.length === 0 ? <p className="results-none">Nothing has ended.</p> : (
          <ul className="kept-rows">
            {kept.closed.map((c) => (
              <li key={c.id}>
                <div>
                  <p><b>{c.name}</b> <span className="es-value--small">{c.email}</span></p>
                  <p className="es-value--small">{OVER[c.note]} · {dayOf(c.closedAt)}</p>
                </div>
              </li>
            ))}
          </ul>
        )
      ) : null}

      <p className="results-note">{count(kept.members.length, 'member', 'members')}.</p>
    </main>
  );
}
