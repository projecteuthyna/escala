'use client';

// Messages: the conversations someone is in beside the one they are reading.
// On a narrow screen it is one or the other.

import { type FormEvent, type KeyboardEvent, type ReactNode, useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { read, send } from '../../api';
import {
  type Card, type Conversation, type Found, type FoundRoom, type Invited, type Listed, type Listing, type Person,
  ask, clock, hueOf, initials, layOut, listWhen, titleOf,
} from '../../messages';

const API = '/api/messages';

type Panel = 'thread' | 'details' | 'person' | 'new-message' | 'new-room';

const PATHS = {
  plus: <><path d="M5 12h14" /><path d="M12 5v14" /></>,
  search: <><circle cx="11" cy="11" r="8" /><path d="m21 21-4.3-4.3" /></>,
  send: <><path d="m5 12 7-7 7 7" /><path d="M12 19V5" /></>,
  back: <path d="m15 18-6-6 6-6" />,
  go: <path d="m9 18 6-6-6-6" />,
  close: <><path d="M18 6 6 18" /><path d="m6 6 12 12" /></>,
  person: <><path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2" /><circle cx="12" cy="7" r="4" /></>,
  people: <><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M22 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" /></>,
} as const;

function Icon({ name, size = 20 }: { name: keyof typeof PATHS; size?: number }) {
  return (
    <svg aria-hidden="true" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      {PATHS[name]}
    </svg>
  );
}

/** A person is round and takes a hue; a room is a stone tile. */
function Av({ id, name, room = false, size }: { id: string; name: string; room?: boolean; size?: 'sm' | 'lg' }) {
  return <span aria-hidden="true" className={`msg-av${size ? ` msg-av--${size}` : ''}${room ? ' msg-av--room' : ` msg-av-${hueOf(id)}`}`}>{initials(name)}</span>;
}

/** A time, written once the page is in the browser, whose clock and language it is told in. */
function When({ at }: { at: string }) {
  const [text, setText] = useState('');
  useEffect(() => setText(listWhen(at)), [at]);
  return <span className="msg-when">{text}</span>;
}

const peopleCount = (n: number): string => (n === 1 ? '1 person' : `${n} people`);

/** Finds neighbours by name, and keeps the ones chosen. With `one`, choosing is the whole act. */
function PeoplePicker({ chosen, onChange, one = false, label, without = [] }: {
  chosen: Person[]; onChange: (people: Person[]) => void; one?: boolean; label: string; without?: string[];
}) {
  const [typed, setTyped] = useState('');
  const [found, setFound] = useState<Person[]>([]);
  useEffect(() => {
    const q = typed.trim();
    if (!q) {
      setFound([]);
      return;
    }
    let stale = false;
    const wait = setTimeout(() => {
      void read<Found>(`${API}/find?q=${encodeURIComponent(q)}`).then((now) => {
        if (!stale && now) setFound(now.people);
      });
    }, 150);
    return () => {
      stale = true;
      clearTimeout(wait);
    };
  }, [typed]);
  const offered = found.filter((p) => !without.includes(p.id) && !chosen.some((c) => c.id === p.id));
  return (
    <div>
      <label className="msg-label">
        {label}
        <span className="msg-field">
          {chosen.map((p) => (
            <span className="msg-chip" key={p.id}>
              <Av id={p.id} name={p.name} size="sm" />{p.name}
              <button type="button" aria-label={`Remove ${p.name}`} onClick={() => onChange(chosen.filter((c) => c.id !== p.id))}><Icon name="close" size={14} /></button>
            </span>
          ))}
          <input value={typed} onChange={(e) => setTyped(e.target.value)} placeholder={chosen.length ? '' : 'Type a name'} autoComplete="off" />
        </span>
      </label>
      {typed.trim() ? (
        <ul className="msg-picks">
          {offered.map((p) => (
            <li key={p.id}>
              <button type="button" className="msg-pick" onClick={() => { onChange(one ? [p] : [...chosen, p]); setTyped(''); }}>
                <Av id={p.id} name={p.name} /><span>{p.name}</span>
              </button>
            </li>
          ))}
          {offered.length === 0 ? <li className="msg-fine">Nobody by that name has opened Messages yet.</li> : null}
        </ul>
      ) : null}
    </div>
  );
}

/** The head of whatever is in the pane, with the way back to the list on a narrow screen. */
function Bar({ onBack, back = 'Conversations', narrowOnly = true, children }: { onBack: () => void; back?: string; narrowOnly?: boolean; children: ReactNode }) {
  return (
    <header className="msg-bar">
      <button type="button" className={`msg-round${narrowOnly ? ' msg-narrow' : ''}`} aria-label={back} onClick={onBack}><Icon name="back" /></button>
      {children}
    </header>
  );
}

function Thread({ conversation, newAfter, onEarlier }: { conversation: Conversation; newAfter: number | null; onEarlier: () => void }) {
  const laid = useMemo(() => layOut(conversation.messages, newAfter), [conversation.messages, newAfter]);
  const room = conversation.kind === 'room';
  return (
    <div className="msg-thread">
      {conversation.more ? <button type="button" className="msg-earlier" onClick={onEarlier}>Earlier messages</button> : null}
      {laid.length === 0 ? <p className="msg-quiet">{room ? 'Nothing has been said here yet.' : `This is the start of your conversation with ${titleOf(conversation)}.`}</p> : null}
      {laid.map((item) => {
        if (item.kind === 'day') return <p className="msg-day" key={item.key}>{item.label}</p>;
        if (item.kind === 'new') return <p className="msg-new" key={item.key} data-new>New</p>;
        if (item.kind === 'joined') return <p className="msg-joined" key={item.key}>{item.text}</p>;
        return (
          <div className={`msg-grp${item.mine ? ' msg-grp--me' : ''}`} key={item.key}>
            {room && !item.mine ? <Av id={item.by} name={item.byName} size="sm" /> : null}
            <div className="msg-col">
              {room && !item.mine ? <p className="msg-from">{item.byName}</p> : null}
              {item.said.map((m) => <p className="msg-b" key={m.id}>{m.text}</p>)}
              <p className="msg-at">{clock(item.at)}</p>
            </div>
          </div>
        );
      })}
    </div>
  );
}

/** One line that grows as it is written in. Return sends; Shift and Return starts a new line. */
function Write({ to, onSend }: { to: string; onSend: (text: string) => Promise<boolean> }) {
  const [text, setText] = useState('');
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);
  const box = useRef<HTMLTextAreaElement>(null);
  useLayoutEffect(() => {
    const el = box.current;
    if (!el) return;
    el.style.height = 'auto';
    el.style.height = `${Math.min(el.scrollHeight + 2, 160)}px`;
  }, [text]);

  async function submit(event?: FormEvent): Promise<void> {
    event?.preventDefault();
    const saying = text.trim();
    if (!saying || busy) return;
    setBusy(true);
    setFailed(false);
    const went = await onSend(saying);
    setBusy(false);
    if (went) setText('');
    else setFailed(true);
    box.current?.focus();
  }
  function key(event: KeyboardEvent<HTMLTextAreaElement>): void {
    if (event.key === 'Enter' && !event.shiftKey && !event.nativeEvent.isComposing) void submit(event);
  }

  return (
    <form className="msg-write" onSubmit={submit}>
      {failed ? <p className="msg-failed" role="alert">That didn’t send. Try again.</p> : null}
      <textarea ref={box} rows={1} value={text} maxLength={4000} aria-label={`Message ${to}`} placeholder={`Message ${to}`} onChange={(e) => setText(e.target.value)} onKeyDown={key} />
      <button type="submit" className="msg-send" aria-label="Send" disabled={!text.trim() || busy}><Icon name="send" /></button>
    </form>
  );
}

/** A room's own page: what it is, who is in it, asking people in, and leaving. */
function Details({ conversation, me, onPerson, onChanged, onLeft }: {
  conversation: Conversation; me: string; onPerson: (id: string) => void; onChanged: () => void; onLeft: () => void;
}) {
  const [asking, setAsking] = useState<Person[]>([]);
  const [asked, setAsked] = useState(false);
  const [leaving, setLeaving] = useState(false);
  const mayInvite = conversation.open || conversation.role === 'owner';

  async function invite(): Promise<void> {
    if ((await send(`${API}/conversations/${conversation.id}/invite`, { people: asking.map((p) => p.id) })) === null) {
      setAsking([]);
      setAsked(true);
      onChanged();
    }
  }
  async function leave(): Promise<void> {
    if ((await send(`${API}/conversations/${conversation.id}/leave`)) === null) onLeft();
  }

  return (
    <div className="msg-form">
      <div className="msg-face">
        <Av id={conversation.id} name={conversation.name} room size="lg" />
        <h2>{conversation.name}</h2>
        {conversation.purpose ? <p>{conversation.purpose}</p> : null}
        <p className="msg-fine">{conversation.open ? 'Open to any resident. Anyone who joins can read what was said before.' : 'By invitation. People who join read only what is said after they come in.'}</p>
      </div>
      <section>
        <h3 className="msg-cap">{peopleCount(conversation.people.length)}</h3>
        <ul className="msg-card">
          {conversation.people.map((p) => (
            <li key={p.id}>
              {p.id === me
                ? <span className="msg-row"><Av id={p.id} name={p.name} size="sm" /><span>{p.name} (you)</span>{p.role === 'owner' ? <em>Owner</em> : null}</span>
                : <button type="button" className="msg-row" onClick={() => onPerson(p.id)}><Av id={p.id} name={p.name} size="sm" /><span>{p.name}</span>{p.role === 'owner' ? <em>Owner</em> : null}<Icon name="go" size={16} /></button>}
            </li>
          ))}
        </ul>
      </section>
      {mayInvite ? (
        <section>
          <PeoplePicker label="Invite neighbours" chosen={asking} onChange={(people) => { setAsking(people); setAsked(false); }} without={conversation.people.map((p) => p.id)} />
          {asking.length ? <button type="button" className="es-btn es-btn--primary es-btn--md msg-act" onClick={invite}>Send {asking.length === 1 ? 'the invitation' : `${asking.length} invitations`}</button> : null}
          {asked ? <p className="msg-fine" role="status">Invited. They join if they accept.</p> : <p className="msg-fine">An invitation is theirs to accept or decline.</p>}
        </section>
      ) : null}
      <section>
        <ul className="msg-card">
          <li>
            {leaving
              ? <span className="msg-row"><span>Leave {conversation.name}?</span><button type="button" className="es-btn es-btn--quiet es-btn--sm" onClick={() => setLeaving(false)}>Stay</button><button type="button" className="es-btn es-btn--danger es-btn--sm" onClick={leave}>Leave</button></span>
              : <button type="button" className="msg-row msg-danger" onClick={() => setLeaving(true)}><span>Leave this room</span></button>}
          </li>
        </ul>
        <p className="msg-fine">The room isn’t told when someone leaves.</p>
      </section>
    </div>
  );
}

/** What one neighbour sees of another: their name, the rooms they share, and the ways to write to them or stop hearing from them. */
function PersonCard({ id, onMessage, onRoom }: { id: string; onMessage: (person: string) => void; onRoom: (room: string) => void }) {
  const [card, setCard] = useState<Card | null | undefined>(undefined);
  const load = useCallback(() => void read<Card>(`${API}/people/${id}`).then(setCard), [id]);
  useEffect(load, [load]);
  if (card === undefined) return <div className="msg-form" />;
  if (card === null) return <div className="msg-form"><p className="msg-quiet">This person isn’t here any more.</p></div>;

  async function block(on: boolean): Promise<void> {
    if ((await send(`${API}/people/${id}/${on ? 'block' : 'unblock'}`)) === null) load();
  }
  return (
    <div className="msg-form">
      <div className="msg-face">
        <Av id={card.id} name={card.name} size="lg" />
        <h2>{card.name}</h2>
        <button type="button" className="es-btn es-btn--primary es-btn--md" onClick={() => onMessage(card.id)}>Message</button>
      </div>
      {card.rooms.length ? (
        <section>
          <h3 className="msg-cap">Rooms you’re both in</h3>
          <ul className="msg-card">
            {card.rooms.map((r) => (
              <li key={r.id}><button type="button" className="msg-row" onClick={() => onRoom(r.id)}><Av id={r.id} name={r.name} room size="sm" /><span>{r.name}</span><Icon name="go" size={16} /></button></li>
            ))}
          </ul>
        </section>
      ) : null}
      <section>
        <ul className="msg-card">
          <li><button type="button" className={`msg-row${card.blocked ? '' : ' msg-danger'}`} onClick={() => block(!card.blocked)}><span>{card.blocked ? `Stop blocking ${card.name}` : `Block ${card.name}`}</span></button></li>
        </ul>
        <p className="msg-fine">{card.blocked ? 'You don’t see what they write, in rooms or to you. They aren’t told.' : 'You won’t see what they write, in rooms or to you. They aren’t told.'}</p>
      </section>
    </div>
  );
}

function NewRoom({ onStarted }: { onStarted: (id: string) => void }) {
  const [name, setName] = useState('');
  const [purpose, setPurpose] = useState('');
  const [open, setOpen] = useState(true);
  const [invite, setInvite] = useState<Person[]>([]);
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);

  async function start(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (!name.trim() || busy) return;
    setBusy(true);
    setFailed(false);
    const started = await ask<{ id: string }>(`${API}/rooms`, { name, purpose, open, invite: invite.map((p) => p.id) });
    setBusy(false);
    if (started) onStarted(started.id);
    else setFailed(true);
  }
  return (
    <form className="msg-form" onSubmit={start}>
      <label className="msg-label">Name<input className="msg-field" value={name} maxLength={60} onChange={(e) => setName(e.target.value)} placeholder="Dog owners" autoFocus /></label>
      <label className="msg-label">What it’s for <span>(optional)</span><input className="msg-field" value={purpose} maxLength={140} onChange={(e) => setPurpose(e.target.value)} placeholder="Walks, sitters and the dog run" /></label>
      <fieldset className="msg-kind">
        <legend className="msg-label">Who can join</legend>
        <ul className="msg-card">
          <li><label className="msg-row"><input type="radio" name="kind" checked={open} onChange={() => setOpen(true)} /><span><b>Any resident</b><small>It can be found by name, and anyone who joins reads what was said before.</small></span></label></li>
          <li><label className="msg-row"><input type="radio" name="kind" checked={!open} onChange={() => setOpen(false)} /><span><b>By invitation</b><small>Only the people in it know it’s there. You invite them, and they read only what is said after they join.</small></span></label></li>
        </ul>
      </fieldset>
      <PeoplePicker label="Invite neighbours (optional)" chosen={invite} onChange={setInvite} />
      {failed ? <p className="msg-failed" role="alert">The room wasn’t started. Try again.</p> : null}
      <div><button type="submit" className="es-btn es-btn--primary es-btn--md" disabled={!name.trim() || busy}>Start the room</button></div>
    </form>
  );
}

/** The conversations, the invitations waiting, and what a search turns up. */
function List({ listing, current, typed, found, onOpen, onJoin, onDecline, onPerson }: {
  listing: Listing; current: string | null; typed: string; found: Found | null;
  onOpen: (id: string) => void; onJoin: (id: string) => void; onDecline: (id: string) => void; onPerson: (id: string) => void;
}) {
  const q = typed.trim().toLowerCase();
  const mine = listing.conversations.filter((c) => !q || titleOf(c).toLowerCase().includes(q));
  // What was found a moment ago can name a room joined since.
  const rooms: FoundRoom[] = (found?.rooms ?? []).filter((r) => !listing.conversations.some((c) => c.id === r.id));
  const people = (found?.people ?? []).filter((p) => !listing.conversations.some((c) => c.with?.id === p.id));
  return (
    <div className="msg-scroll">
      {!q && listing.invitations.length ? (
        <section>
          <h2 className="msg-cap">Invitations</h2>
          <ul>
            {listing.invitations.map((i: Invited) => (
              <li className="msg-conv msg-conv--asked" key={i.id}>
                <Av id={i.id} name={i.name} room />
                <span className="msg-main"><span className="msg-name">{i.name}</span><span className="msg-last">{i.invitedBy} invited you</span></span>
                <span className="msg-answers">
                  <button type="button" className="es-btn es-btn--primary es-btn--sm" onClick={() => onJoin(i.id)}>Join</button>
                  <button type="button" className="es-btn es-btn--quiet es-btn--sm" onClick={() => onDecline(i.id)}>Decline</button>
                </span>
              </li>
            ))}
          </ul>
        </section>
      ) : null}
      <ul>
        {mine.map((c: Listed) => (
          <li key={c.id}>
            <button type="button" className={`msg-conv${c.unread ? ' msg-conv--new' : ''}`} aria-current={c.id === current ? 'true' : undefined} onClick={() => onOpen(c.id)}>
              <Av id={c.with?.id ?? c.id} name={titleOf(c)} room={c.kind === 'room'} />
              <span className="msg-main">
                <span className="msg-name">{titleOf(c)}</span>
                <span className="msg-last">{c.lastText ? `${c.lastMine ? 'You: ' : c.kind === 'room' && c.lastBy ? `${c.lastBy.split(' ')[0]}: ` : ''}${c.lastText}` : c.kind === 'room' ? c.purpose || peopleCount(c.people) : 'Not started yet'}</span>
              </span>
              <span className="msg-meta">
                <When at={c.lastAt} />
                {c.unread ? <span className="msg-badge" aria-label={`${c.unread} new`}>{c.unread > 99 ? '99+' : c.unread}</span> : null}
              </span>
            </button>
          </li>
        ))}
      </ul>
      {!q && mine.length === 0 && listing.invitations.length === 0 ? <p className="msg-quiet">No conversations yet. Use + to message a neighbour or start a room.</p> : null}
      {q && people.length ? (
        <section>
          <h2 className="msg-cap">Neighbours</h2>
          <ul>
            {people.map((p) => (
              <li key={p.id}><button type="button" className="msg-conv" onClick={() => onPerson(p.id)}><Av id={p.id} name={p.name} /><span className="msg-main"><span className="msg-name">{p.name}</span></span></button></li>
            ))}
          </ul>
        </section>
      ) : null}
      {rooms.length ? (
        <section>
          <h2 className="msg-cap">{q ? 'Open rooms' : 'Open rooms you could join'}</h2>
          <ul>
            {rooms.map((r) => (
              <li className="msg-conv msg-conv--asked" key={r.id}>
                <Av id={r.id} name={r.name} room />
                <span className="msg-main"><span className="msg-name">{r.name}</span><span className="msg-last">{r.purpose || peopleCount(r.people)}</span></span>
                <span className="msg-answers"><button type="button" className="es-btn es-btn--secondary es-btn--sm" onClick={() => onJoin(r.id)}>Join</button></span>
              </li>
            ))}
          </ul>
        </section>
      ) : null}
      {q && mine.length === 0 && people.length === 0 && rooms.length === 0 && found ? <p className="msg-quiet">Nothing by that name.</p> : null}
    </div>
  );
}

const EMPTY: Listing = { me: { id: '', name: '' }, conversations: [], invitations: [] };

export function Messages({ arrived, first }: { arrived: Listing | null; first: string | null }) {
  const [listing, setListing] = useState<Listing>(arrived ?? EMPTY);
  const [reached, setReached] = useState(arrived !== null);
  const [current, setCurrent] = useState<string | null>(first);
  const [panel, setPanel] = useState<Panel>('thread');
  const [person, setPerson] = useState<string | null>(null);
  const [conversation, setConversation] = useState<Conversation | null>(null);
  const [newAfter, setNewAfter] = useState<number | null>(null);
  const [menu, setMenu] = useState(false);
  const [typed, setTyped] = useState('');
  const [found, setFound] = useState<Found | null>(null);
  // On a narrow screen, whether the pane is in front of the list.
  const [inPane, setInPane] = useState(first !== null);
  const scroller = useRef<HTMLDivElement>(null);
  const stick = useRef<'bottom' | 'new' | { from: number } | null>(null);
  const currentRef = useRef(current);
  currentRef.current = current;

  const refreshList = useCallback(async (): Promise<void> => {
    const now = await read<Listing>(API);
    setReached(now !== null);
    if (now) setListing(now);
  }, []);

  /** Reads the latest of a conversation, keeping any earlier pages already on the screen. */
  const refreshConversation = useCallback(async (id: string, opening = false): Promise<void> => {
    const now = await read<Conversation>(`${API}/conversations/${id}`);
    if (currentRef.current !== id) return;
    if (!now) {
      if (opening) {
        setCurrent(null);
        setConversation(null);
        setInPane(false);
      }
      return;
    }
    const el = scroller.current;
    const nearEnd = !el || el.scrollHeight - el.scrollTop - el.clientHeight < 120;
    if (opening) {
      setNewAfter(now.messages.some((m) => m.kind === 'said' && !m.mine && m.id > now.readTo) ? now.readTo : null);
      stick.current = 'new';
    } else if (nearEnd) {
      stick.current = 'bottom';
    }
    setConversation((old) => {
      const firstNow = now.messages[0]?.id;
      if (opening || !old || old.id !== now.id || firstNow === undefined) return now;
      const earlier = old.messages.filter((m) => m.id < firstNow);
      return { ...now, messages: [...earlier, ...now.messages], more: earlier.length ? old.more : now.more };
    });
    const last = now.messages[now.messages.length - 1]?.id ?? 0;
    if (last > now.readTo && document.visibilityState === 'visible') {
      await send(`${API}/conversations/${id}/read`, { to: last });
      void refreshList();
    }
  }, [refreshList]);

  // Opening a conversation reads it; its address keeps the place across a reload.
  useEffect(() => {
    setConversation(null);
    if (current) void refreshConversation(current, true);
    window.history.replaceState(null, '', current ? `/messages?c=${current}` : '/messages');
  }, [current, refreshConversation]);

  // Hearing of changes as they happen, and catching up on coming back to the page.
  useEffect(() => {
    const catchUp = (): void => {
      if (document.visibilityState !== 'visible') return;
      void refreshList();
      if (currentRef.current) void refreshConversation(currentRef.current);
    };
    const events = typeof EventSource === 'undefined' ? null : new EventSource(`${API}/events`);
    if (events) {
      events.onmessage = (event) => {
        void refreshList();
        if (event.data === currentRef.current) void refreshConversation(event.data);
      };
    }
    document.addEventListener('visibilitychange', catchUp);
    const now = setInterval(catchUp, 60_000);
    void refreshList();
    return () => {
      events?.close();
      document.removeEventListener('visibilitychange', catchUp);
      clearInterval(now);
    };
  }, [refreshList, refreshConversation]);

  // What a search turns up beyond one's own conversations; with nothing typed, the open rooms there are to join.
  useEffect(() => {
    let stale = false;
    const wait = setTimeout(() => {
      void read<Found>(`${API}/find?q=${encodeURIComponent(typed.trim())}`).then((now) => {
        if (!stale) setFound(now);
      });
    }, typed ? 150 : 0);
    return () => {
      stale = true;
      clearTimeout(wait);
    };
  }, [typed, listing.conversations.length]);

  // Where the thread rests after it changes: at what is new, at its end, or where it was when earlier messages came in above.
  useLayoutEffect(() => {
    const el = scroller.current;
    const how = stick.current;
    if (!el || !how || !conversation) return;
    stick.current = null;
    if (typeof how === 'object') {
      el.scrollTop = el.scrollHeight - how.from;
      return;
    }
    const mark = how === 'new' ? el.querySelector<HTMLElement>('[data-new]') : null;
    el.scrollTop = mark ? Math.max(mark.offsetTop - 16, 0) : el.scrollHeight;
  }, [conversation]);

  function open(id: string): void {
    setPanel('thread');
    setInPane(true);
    setMenu(false);
    if (id === current) void refreshConversation(id);
    else setCurrent(id);
  }
  function show(next: Panel): void {
    setPanel(next);
    setInPane(true);
    setMenu(false);
  }
  async function say(text: string): Promise<boolean> {
    if (!current || !(await ask<{ id: number }>(`${API}/conversations/${current}/messages`, { text }))) return false;
    setNewAfter(null);
    stick.current = 'bottom';
    await refreshConversation(current);
    stick.current = 'bottom';
    void refreshList();
    return true;
  }
  async function earlier(): Promise<void> {
    const oldest = conversation?.messages[0]?.id;
    if (!conversation || oldest === undefined) return;
    const page = await read<Conversation>(`${API}/conversations/${conversation.id}?before=${oldest}`);
    if (!page) return;
    const el = scroller.current;
    if (el) stick.current = { from: el.scrollHeight - el.scrollTop };
    setConversation((old) => (old && old.id === page.id ? { ...old, messages: [...page.messages, ...old.messages], more: page.more } : old));
  }
  async function join(id: string): Promise<void> {
    if ((await send(`${API}/conversations/${id}/join`)) === null) {
      await refreshList();
      setTyped('');
      open(id);
    } else {
      void refreshList();
    }
  }
  async function decline(id: string): Promise<void> {
    await send(`${API}/conversations/${id}/decline`);
    void refreshList();
  }
  async function message(other: string): Promise<void> {
    const started = await ask<{ id: string }>(`${API}/direct`, { person: other });
    if (!started) return;
    await refreshList();
    setTyped('');
    open(started.id);
  }
  function seePerson(id: string): void {
    setPerson(id);
    show('person');
  }

  const room = conversation?.kind === 'room';
  let pane: ReactNode;
  if (panel === 'new-message') {
    pane = (
      <>
        <Bar onBack={() => setInPane(false)}><h1 className="msg-barname">New message</h1></Bar>
        <div className="msg-scroll" key="s2"><div className="msg-form"><PeoplePicker one label="To" chosen={[]} onChange={(people) => people[0] && void message(people[0].id)} /><p className="msg-fine">You can write to any neighbour who has opened Messages.</p></div></div>
      </>
    );
  } else if (panel === 'new-room') {
    pane = (
      <>
        <Bar onBack={() => setInPane(false)}><h1 className="msg-barname">New room</h1></Bar>
        <div className="msg-scroll" key="s3"><NewRoom onStarted={(id) => { void refreshList(); open(id); }} /></div>
      </>
    );
  } else if (panel === 'person' && person) {
    pane = (
      <>
        <Bar narrowOnly={false} back="Back" onBack={() => (current ? setPanel('thread') : setInPane(false))}><h1 className="msg-barname">Neighbour</h1></Bar>
        <div className="msg-scroll" key="s4"><PersonCard id={person} onMessage={(id) => void message(id)} onRoom={open} /></div>
      </>
    );
  } else if (panel === 'details' && conversation && room) {
    pane = (
      <>
        <Bar narrowOnly={false} back="Back to the room" onBack={() => setPanel('thread')}><h1 className="msg-barname">Room details</h1></Bar>
        <div className="msg-scroll" key="s5">
          <Details conversation={conversation} me={listing.me.id} onPerson={seePerson} onChanged={() => void refreshConversation(conversation.id)}
            onLeft={() => { setCurrent(null); setInPane(false); setPanel('thread'); void refreshList(); }} />
        </div>
      </>
    );
  } else if (conversation) {
    const title = titleOf(conversation);
    const about = (): void => (room ? setPanel('details') : conversation.with ? seePerson(conversation.with.id) : undefined);
    pane = (
      <>
        <Bar onBack={() => setInPane(false)}>
          <button type="button" className="msg-head" onClick={about} aria-label={`${title}, details`}>
            <Av id={conversation.with?.id ?? conversation.id} name={title} room={room} />
            <span className="msg-main">
              <span className="msg-barname">{title}</span>
              {room ? <span className="msg-barsub">{peopleCount(conversation.people.length)}{conversation.purpose ? ` · ${conversation.purpose}` : ''}</span> : null}
            </span>
          </button>
        </Bar>
        <div className="msg-scroll msg-scroll--thread" key={`thread-${conversation.id}`} ref={scroller}><Thread conversation={conversation} newAfter={newAfter} onEarlier={() => void earlier()} /></div>
        <Write key={`write-${conversation.id}`} to={title} onSend={say} />
      </>
    );
  } else {
    pane = current ? null : <p className="msg-quiet msg-rest">Choose a conversation, or use + to start one.</p>;
  }

  return (
    <main className="msg" data-show={inPane ? 'pane' : 'list'}>
      <section className="msg-list" aria-label="Conversations">
        <div className="msg-top">
          <h1 className="msg-title">Messages</h1>
          <div className="msg-plus">
            <button type="button" className="msg-round msg-round--accent" aria-label="New" aria-haspopup="menu" aria-expanded={menu} onClick={() => setMenu(!menu)}><Icon name="plus" /></button>
            {menu ? (
              <div className="msg-menu" role="menu">
                <button type="button" role="menuitem" onClick={() => show('new-message')}><span className="msg-ico"><Icon name="person" /></span><span><b>Message a neighbour</b><small>Between the two of you</small></span></button>
                <button type="button" role="menuitem" onClick={() => show('new-room')}><span className="msg-ico"><Icon name="people" /></span><span><b>Start a room</b><small>A conversation for a group</small></span></button>
              </div>
            ) : null}
          </div>
        </div>
        <label className="msg-search"><Icon name="search" size={16} /><input type="search" value={typed} onChange={(e) => setTyped(e.target.value)} placeholder="Search" aria-label="Search conversations, neighbours and open rooms" /></label>
        {reached ? null : <p className="msg-failed" role="alert">Messages can’t be reached right now.</p>}
        <List listing={listing} current={panel === 'thread' ? current : null} typed={typed} found={found} onOpen={open} onJoin={(id) => void join(id)} onDecline={(id) => void decline(id)} onPerson={seePerson} />
      </section>
      <section className="msg-pane" aria-label="Conversation">{pane}</section>
    </main>
  );
}
