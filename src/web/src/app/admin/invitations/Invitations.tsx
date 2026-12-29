'use client';

// The invitation codes that let people in with no request: making one, who
// has used each, and stopping one.

import { type FormEvent, type ReactNode, useState } from 'react';
import { read, send } from '../../../api';
import { type Invitation, type Kept, joinPath, longDay, spaced } from '../../../membership';
import { Button } from '../../../../design/components/index.js';
import { Act, dayOf } from '../../../site/results';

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
  const { code, note, by, max, used, over, expiresOn } = invitation;
  const uses = max === undefined ? `${used.length} joined` : `${used.length} of ${max} used`;
  const stands = over === 'full' ? 'Full' : over === 'canceled' ? 'Canceled' : !expiresOn ? 'Good until canceled' : `${over === 'expired' ? 'Expired' : 'Good until'} ${longDay(expiresOn)}`;
  return (
    <li className={fresh ? 'inv--fresh' : undefined}>
      <div className="inv-row">
        <div className="inv-main">
          <p className="inv-code">{spaced(code)}</p>
          {note || by ? <p className="es-value--small">{note || `From ${by}`}</p> : null}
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
          {used.map((use, at) => <li key={at}>{use.name || 'No longer a member'} <span className="es-value--small">{dayOf(use.at)}</span></li>)}
        </ul>
      ) : null}
    </li>
  );
}

export function Invitations({ arrived }: { arrived: Invitation[] | null }) {
  const [invitations, setInvitations] = useState(arrived);
  const [fresh, setFresh] = useState<string | null>(null);

  async function reread(): Promise<Invitation[] | null> {
    const now = (await read<Kept>('/api/membership/kept'))?.invitations ?? null;
    setInvitations(now);
    return now;
  }

  /** Makes a code and reads them again, so the new one is at the top. */
  async function make(max: number, note: string): Promise<boolean> {
    const had = new Set(invitations?.map((i) => i.code));
    if ((await send('/api/membership/kept/invitations', { max, note })) !== null) return false;
    setFresh((await reread())?.find((i) => !had.has(i.code))?.code ?? null);
    return true;
  }

  async function cancel(code: string): Promise<void> {
    if (!window.confirm(`Cancel ${spaced(code)}? Nobody else will be able to use it.`)) return;
    if ((await send(`/api/membership/kept/invitations/${code}/cancel`, {})) === null) await reread();
  }

  if (invitations === null) {
    return <main className="kept adm-in"><h2 className="sv-display">Invitations</h2><p className="sv-prose">The invitations can’t be read right now.</p></main>;
  }
  const one = (i: Invitation): ReactNode => <Invited key={i.code} invitation={i} fresh={i.code === fresh} cancel={() => cancel(i.code)} />;
  const past = invitations.filter((i) => i.over);
  return (
    <main className="kept adm-in">
      <h2 className="sv-display">Invitations</h2>
      <MakeInvitation make={make} />
      <ul className="inv-list">{invitations.filter((i) => !i.over).map(one)}</ul>
      {past.length > 0 ? (
        <>
          <h3 className="es-eyebrow inv-past-head">No longer usable</h3>
          <ul className="inv-list inv-list--past">{past.map(one)}</ul>
        </>
      ) : null}
    </main>
  );
}
