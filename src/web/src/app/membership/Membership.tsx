'use client';

// The membership, for whoever keeps it: who is asking and what each one
// chose, who is waiting on a code, who the members are, what has ended, and
// the invitation codes that let people in with no request.

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { type FormEvent, type ReactNode, useCallback, useState } from 'react';
import { read, send } from '../../api';
import { Button, Facts, Field, Tabs } from '../../../design/components/index.js';
import { type Asking, type Invitation, type Kept, joinPath, longDay, spaced } from '../../membership';
import { Act, count, dayOf, moment } from '../../site/results';

type Tab = 'asking' | 'waiting' | 'members' | 'closed' | 'invitations';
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
      <Facts
        className="kept-facts"
        facts={[
          { label: 'Chose', value: asked.way === 'email' ? 'Confirm by email' : 'Code at the front desk' },
          { label: 'Wrote', value: asked.wrote },
          { label: 'Signed in with', value: asked.email || 'No email' },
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

/** Making an invitation code: how many people it is for, and a note for whoever made it. */
function MakeInvitation({ make }: { make: (max: number, note: string) => Promise<boolean> }) {
  const [max, setMax] = useState('1');
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);
  const people = Number.parseInt(max, 10);
  const good = /^\d+$/.test(max.trim()) && people >= 1 && people <= 10000;

  async function submit(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (!good || busy) return;
    setBusy(true);
    if (await make(people, note.trim())) {
      setMax('1');
      setNote('');
    }
    setBusy(false);
  }

  return (
    <form className="inv-make" onSubmit={(event) => void submit(event)}>
      <p className="inv-make-line">
        A new code that up to{' '}
        <input type="text" inputMode="numeric" maxLength={5} aria-label="How many people can use it" value={max} onChange={(event) => setMax(event.target.value)} />
        {' '}{max.trim() === '1' ? 'person' : 'people'} can use.
      </p>
      <input className="inv-note" type="text" maxLength={80} placeholder="A note for yourself, such as who it’s for" aria-label="A note for yourself" value={note} onChange={(event) => setNote(event.target.value)} />
      <Button type="submit" disabled={busy || !good}>Make an invitation code</Button>
    </form>
  );
}

/** Copies something, and says so. */
function Copy({ label, what }: { label: string; what: () => string }) {
  const [copied, setCopied] = useState(false);
  return (
    <Button
      variant="secondary" size="sm"
      onClick={() => void navigator.clipboard?.writeText(what()).then(() => { setCopied(true); setTimeout(() => setCopied(false), 2000); }, () => undefined)}
    >{copied ? 'Copied' : label}</Button>
  );
}

/** An invitation code: how much of it is used, by whom, and until when it is good. */
function Invited({ invitation, fresh, cancel }: { invitation: Invitation; fresh: boolean; cancel: () => Promise<void> }) {
  const [open, setOpen] = useState(false);
  const { code, note, max, used, over, expiresOn } = invitation;
  const uses = `${used.length} of ${max} used`;
  const stands = over === 'full' ? 'Full' : over === 'canceled' ? 'Canceled' : over === 'expired' ? `Expired ${longDay(expiresOn)}` : `Good until ${longDay(expiresOn)}`;
  return (
    <li className={fresh ? 'inv--fresh' : undefined}>
      <div className="inv-row">
        <div className="inv-main">
          <p className="inv-code">{spaced(code)}</p>
          {note ? <p className="es-value--small">{note}</p> : null}
        </div>
        <div className="inv-state">
          {used.length > 0
            ? <button type="button" className="inv-who" aria-expanded={open} onClick={() => setOpen(!open)}>{uses}</button>
            : <span className="inv-who">{uses}</span>}
          <span className="es-value--small">{stands}</span>
        </div>
        <div className="kept-acts inv-acts">
          {over ? null : (
            <>
              <Copy label="Copy code" what={() => spaced(code)} />
              <Copy label="Copy link" what={() => `${window.location.origin}${joinPath(code)}`} />
              <Act variant="quiet" act={cancel}>Cancel</Act>
            </>
          )}
        </div>
      </div>
      {open ? (
        <ul className="inv-used">
          {used.map((use, at) => <li key={at}>{use.name || 'Account deleted'} <span className="es-value--small">{dayOf(use.at)}</span></li>)}
        </ul>
      ) : null}
    </li>
  );
}

export function Membership({ arrived }: { arrived: Kept | null }) {
  const router = useRouter();
  const [kept, setKept] = useState<Kept | null>(arrived);
  const [tab, setTab] = useState<Tab>('asking');
  const [open, setOpen] = useState<string | null>(null);
  const [fresh, setFresh] = useState<string | null>(null);
  const reread = useCallback(async (): Promise<void> => setKept(await read<Kept>('/api/membership/kept')), []);

  /** Changes something on the server, then reads the membership again. */
  async function act(path: string, body?: unknown, ask?: string): Promise<void> {
    if (ask && !window.confirm(ask)) return;
    if ((await send(`/api/membership/kept/${path}`, body ?? {})) === null) await reread();
  }

  /** Makes an invitation code and reads the membership again, so the new code is at the top. */
  async function invite(max: number, note: string): Promise<boolean> {
    const had = new Set(kept?.invitations.map((i) => i.code));
    if ((await send('/api/membership/kept/invitations', { max, note })) !== null) return false;
    const now = await read<Kept>('/api/membership/kept');
    setKept(now);
    setFresh(now?.invitations.find((i) => !had.has(i.code))?.code ?? null);
    return true;
  }

  if (kept === null) {
    return <main className="kept"><h1 className="sv-display">Membership</h1><p className="sv-prose">The membership can’t be read right now.</p></main>;
  }
  const asked = kept.asking.find((a) => a.id === open) ?? kept.asking[0];
  const tabs: Array<[Tab, string, number]> = [
    ['asking', 'Asking', kept.asking.length], ['waiting', 'Waiting on a code', kept.waiting.length],
    ['members', 'Members', kept.members.length], ['closed', 'Ended', kept.closed.length],
    ['invitations', 'Invitations', kept.invitations.filter((i) => !i.over).length],
  ];
  const invitation = (i: Invitation): ReactNode => (
    <Invited
      key={i.code} invitation={i} fresh={i.code === fresh}
      cancel={() => act(`invitations/${i.code}/cancel`, undefined, `Cancel ${spaced(i.code)}? Nobody else will be able to use it.`)}
    />
  );
  const past = kept.invitations.filter((i) => i.over);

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

      <Tabs label="Membership" value={tab} onChange={(value) => setTab(value as Tab)} tabs={tabs.map(([id, name, n]) => ({ value: id, label: name, count: n }))} />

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
                    {m.invitation ? ` · Invitation ${spaced(m.invitation)}` : ''}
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
                {c.note === 'ended' ? (
                  <div className="kept-acts">
                    <Act variant="quiet" act={() => act(`${c.id}/let-back`, undefined, `Let ${c.name} back in?`)}>Let back in</Act>
                  </div>
                ) : null}
              </li>
            ))}
          </ul>
        )
      ) : null}

      {tab === 'invitations' ? (
        <>
          <MakeInvitation make={invite} />
          <ul className="inv-list">{kept.invitations.filter((i) => !i.over).map(invitation)}</ul>
          {past.length > 0 ? (
            <>
              <h2 className="es-eyebrow inv-past-head">No longer usable</h2>
              <ul className="inv-list inv-list--past">{past.map(invitation)}</ul>
            </>
          ) : null}
        </>
      ) : null}

      <p className="results-note">{count(kept.members.length, 'member', 'members')}.</p>
    </main>
  );
}
