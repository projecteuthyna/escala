'use client';

// Messages: the conversations someone is in beside the one they are reading.
// On a narrow screen it is one or the other.

import { useRouter } from 'next/navigation';
import { type FormEvent, type ReactNode, useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { IconPlus } from '../../../design/components/Icons.jsx';
import {
  Avatar, Badge, Bar, Bubble, Button, Chip, Composer, Field, IconButton, List, Marker, Options, Row,
  Scroll, Scrollwork, Search, Split, Thread, Turn,
} from '../../../design/components/index.js';
import { read, send } from '../../api';
import {
  type Conversation, type Found, type FoundPerson, type FoundRoom, type Invited, type Listed, type Listing, type Person,
  ask, clock, hueOf, initials, layOut, listWhen, tileMark, titleOf,
} from '../../messages';
import { hearChanges, refreshUnread } from '../../site/unread';

const API = '/api/messages';

type Panel = 'thread' | 'details' | 'new-message' | 'new-room';

/** A person is round and takes a hue; a room is a stone tile. */
function Av({ id, name, room = false, size }: { id: string; name: string; room?: boolean; size?: 'xs' | 'sm' | 'lg' }) {
  return room
    ? <Avatar name={name} shape="tile" mark={tileMark(name)} size={size} />
    : <Avatar name={name} mark={initials(name)} hue={hueOf(id)} size={size} />;
}

/** A time, written once the page is in the browser, whose clock and language it is told in. */
function When({ at }: { at: string }) {
  const [text, setText] = useState('');
  useEffect(() => setText(listWhen(at)), [at]);
  return <>{text}</>;
}

const peopleCount = (n: number): string => (n === 1 ? '1 person' : `${n} people`);

/** Finds neighbors by name or unit, and keeps the ones chosen. */
function PeoplePicker({ chosen, onChange, label, without = [] }: {
  chosen: Person[]; onChange: (people: Person[]) => void; label: ReactNode; without?: string[];
}) {
  const [typed, setTyped] = useState('');
  const [found, setFound] = useState<FoundPerson[]>([]);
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
      <Field
        label={label} value={typed} onChange={(e) => setTyped(e.target.value)} placeholder={chosen.length ? '' : 'Name or unit'} autoComplete="off"
        before={chosen.map((p) => (
          <Chip key={p.id} leading={<Av id={p.id} name={p.name} size="xs" />} removeLabel={`Remove ${p.name}`} onRemove={() => onChange(chosen.filter((c) => c.id !== p.id))}>{p.name}</Chip>
        ))}
      />
      {typed.trim() ? (
        <List className="msg-picks">
          {offered.map((p) => (
            <Row key={p.id} leading={<Av id={p.id} name={p.name} />} name={p.name} line={p.unit ? `Unit ${p.unit}` : null} onClick={() => { onChange([...chosen, p]); setTyped(''); }} />
          ))}
        </List>
      ) : null}
      {typed.trim() && offered.length === 0 ? <p className="msg-fine">No neighbors match.</p> : null}
    </div>
  );
}

function Said({ conversation, newAfter, onEarlier }: { conversation: Conversation; newAfter: number | null; onEarlier: () => void }) {
  const laid = useMemo(() => layOut(conversation.messages, newAfter), [conversation.messages, newAfter]);
  const room = conversation.kind === 'room';
  return (
    <Thread>
      {conversation.more ? <Button className="msg-earlier" variant="secondary" size="sm" onClick={onEarlier}>Earlier messages</Button> : null}
      {room && !conversation.more ? (
        <Scrollwork className="msg-start" title={conversation.name} line={conversation.purpose || null}
          note={`${peopleCount(conversation.people.length)} · ${conversation.open ? 'Open to any resident' : 'By invitation'}`} />
      ) : null}
      {laid.length === 0 ? <p className="msg-quiet">{room ? 'Nothing has been said here yet.' : `This is the start of your conversation with ${titleOf(conversation)}.`}</p> : null}
      {laid.map((item) => {
        if (item.kind === 'day') return <Marker key={item.key}>{item.label}</Marker>;
        if (item.kind === 'new') return <Marker kind="new" key={item.key} data-new>New</Marker>;
        if (item.kind === 'joined') return <Marker kind="note" key={item.key}>{item.text}</Marker>;
        return (
          <Turn key={item.key} mine={item.mine} from={room ? item.byName : null} avatar={room ? <Av id={item.by} name={item.byName} size="sm" /> : null} at={clock(item.at)}>
            {item.said.map((m) => <Bubble key={m.id}>{m.text}</Bubble>)}
          </Turn>
        );
      })}
    </Thread>
  );
}

/** One line that grows as it is written in. Return sends; Shift and Return starts a new line. */
function Write({ to, onSend }: { to: string; onSend: (text: string) => Promise<boolean> }) {
  const [failed, setFailed] = useState(false);
  return (
    <div className="msg-write">
      <Composer line maxLength={4000} aria-label={`Message ${to}`} placeholder={`Message ${to}`}
        note={failed ? <span className="msg-failed" role="alert">That didn’t send. Try again.</span> : null}
        onSend={async (text: string) => {
          const went = await onSend(text);
          setFailed(!went);
          return went;
        }} />
    </div>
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
        <h2 className="msg-place">{conversation.name}</h2>
        {conversation.purpose ? <p>{conversation.purpose}</p> : null}
        <p className="msg-fine">{conversation.open ? 'Open to any resident. Anyone who joins can read what was said before.' : 'By invitation. People who join read only what is said after they come in.'}</p>
      </div>
      <List card label={peopleCount(conversation.people.length)} level={3}>
        {conversation.people.map((p) => (
          p.id === me
            ? <Row key={p.id} leading={<Av id={p.id} name={p.name} size="sm" />} title={`${p.name} (you)`} note={p.role === 'owner' ? 'Owner' : null} />
            : <Row key={p.id} leading={<Av id={p.id} name={p.name} size="sm" />} title={p.name} note={p.role === 'owner' ? 'Owner' : null} go onClick={() => onPerson(p.id)} />
        ))}
      </List>
      {mayInvite ? (
        <section>
          <PeoplePicker label="Invite neighbors" chosen={asking} onChange={(people) => { setAsking(people); setAsked(false); }} without={conversation.people.map((p) => p.id)} />
          {asking.length ? <Button className="msg-act" onClick={invite}>Send {asking.length === 1 ? 'the invitation' : `${asking.length} invitations`}</Button> : null}
          {asked ? <p className="msg-fine" role="status">Invited. They join if they accept.</p> : <p className="msg-fine">An invitation is theirs to accept or decline.</p>}
        </section>
      ) : null}
      <section>
        <List card>
          {leaving
            ? <Row title={`Leave ${conversation.name}?`}><Button variant="quiet" size="sm" onClick={() => setLeaving(false)}>Stay</Button><Button variant="danger" size="sm" onClick={leave}>Leave</Button></Row>
            : <Row title="Leave this room" tone="critical" onClick={() => setLeaving(true)} />}
        </List>
        <p className="msg-fine">The room isn’t told when someone leaves.</p>
      </section>
    </div>
  );
}

/** Who a message is to: a neighbor, or a room. All of them are here to look through, and typing narrows them. */
function NewMessage({ listing, onNeighbor, onRoom, onJoin, onNewRoom }: {
  listing: Listing; onNeighbor: (id: string) => void; onRoom: (id: string) => void; onJoin: (id: string) => void; onNewRoom: () => void;
}) {
  const [typed, setTyped] = useState('');
  // Undefined until it is read, and null when it couldn't be.
  const [all, setAll] = useState<Found | null | undefined>(undefined);
  useEffect(() => {
    let gone = false;
    void read<Found>(`${API}/find?all=true`).then((now) => {
      if (!gone) setAll(now);
    });
    return () => { gone = true; };
  }, []);

  const q = typed.trim().toLowerCase();
  const unit = q.replace(/^(unit\b|apt\b\.?|#)\s*(?=\S)/, '');
  const mine = listing.conversations.filter((c) => c.kind === 'room' && `${c.name}\n${c.purpose}`.toLowerCase().includes(q));
  const others = (all?.rooms ?? []).filter((r) => `${r.name}\n${r.purpose}`.toLowerCase().includes(q) && !listing.conversations.some((c) => c.id === r.id));
  const people = (all?.people ?? []).filter((p) => p.name.toLowerCase().includes(q) || p.unit.toLowerCase().startsWith(unit));
  const noRooms = mine.length + others.length === 0;
  return (
    <div className="msg-form">
      <Field label="To" value={typed} onChange={(e) => setTyped(e.target.value)} placeholder="A neighbor, a unit or a room" autoComplete="off"
        autoFocus={window.matchMedia?.('(pointer: fine)').matches} />
      {all === null ? <p className="msg-failed" role="alert">Your neighbors can’t be reached right now. Try again in a moment.</p> : null}
      {all && q && noRooms && people.length === 0 ? <p className="msg-quiet">No neighbors or rooms match.</p> : null}
      {q && noRooms && people.length ? null : (
        <List label="Rooms">
          {mine.map((r) => <Row key={r.id} leading={<Av id={r.id} name={r.name} room />} name={r.name} line={r.purpose || peopleCount(r.people)} onClick={() => onRoom(r.id)} />)}
          {others.map((r) => (
            <Row key={r.id} wrap leading={<Av id={r.id} name={r.name} room />} name={r.name} line={r.purpose || peopleCount(r.people)}>
              <Button variant="secondary" size="sm" onClick={() => onJoin(r.id)}>Join</Button>
            </Row>
          ))}
          <Row key="new" leading={<span className="msg-new"><IconPlus /></span>} title="Start a room" line="Don’t see the one you want?" onClick={onNewRoom} />
        </List>
      )}
      {people.length ? (
        <List label="Neighbors">
          {people.map((p) => <Row key={p.id} leading={<Av id={p.id} name={p.name} />} name={p.name} line={p.unit ? `Unit ${p.unit}` : null} onClick={() => onNeighbor(p.id)} />)}
        </List>
      ) : null}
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
      <Field label="Name" value={name} maxLength={60} onChange={(e) => setName(e.target.value)} placeholder="Dog owners" autoFocus />
      <Field label={<>What it’s for <span className="msg-optional">(optional)</span></>} value={purpose} maxLength={140} onChange={(e) => setPurpose(e.target.value)} placeholder="Walks, sitters and the dog run" />
      <div>
        <p className="msg-label" id="msg-kind">Who can join</p>
        <Options aria-labelledby="msg-kind" defaultValue="open" onChange={(value) => setOpen(value === 'open')} options={[
          { value: 'open', label: 'Any resident', line: 'It can be found by name, and anyone who joins reads what was said before.' },
          { value: 'invited', label: 'By invitation', line: 'Only the people in it know it’s there. You invite them, and they read only what is said after they join.' },
        ]} />
      </div>
      <PeoplePicker label={<>Invite neighbors <span className="msg-optional">(optional)</span></>} chosen={invite} onChange={setInvite} />
      {failed ? <p className="msg-failed" role="alert">The room wasn’t started. Try again.</p> : null}
      <div><Button type="submit" disabled={!name.trim() || busy}>Start the room</Button></div>
    </form>
  );
}

/** The conversations, the invitations waiting, and what a search turns up. */
function Conversations({ listing, current, typed, found, onOpen, onJoin, onDecline, onPerson }: {
  listing: Listing; current: string | null; typed: string; found: Found | null;
  onOpen: (id: string) => void; onJoin: (id: string) => void; onDecline: (id: string) => void; onPerson: (id: string) => void;
}) {
  const q = typed.trim().toLowerCase();
  const mine = listing.conversations.filter((c) => !q || titleOf(c).toLowerCase().includes(q) || found?.people.some((p) => p.id === c.with?.id));
  // What was found a moment ago can name a room joined since.
  const rooms: FoundRoom[] = (found?.rooms ?? []).filter((r) => !listing.conversations.some((c) => c.id === r.id));
  const people = (found?.people ?? []).filter((p) => !listing.conversations.some((c) => c.with?.id === p.id));
  return (
    <Scroll>
      {!q && listing.invitations.length ? (
        <List label="Invitations">
          {listing.invitations.map((i: Invited) => (
            <Row key={i.id} wrap leading={<Av id={i.id} name={i.name} room />} name={i.name} line={`${i.invitedBy} invited you`}>
              <Button size="sm" onClick={() => onJoin(i.id)}>Join</Button>
              <Button variant="quiet" size="sm" onClick={() => onDecline(i.id)}>Decline</Button>
            </Row>
          ))}
        </List>
      ) : null}
      {mine.length ? (
        <List>
          {mine.map((c: Listed) => (
            <Row key={c.id} leading={<Av id={c.with?.id ?? c.id} name={titleOf(c)} room={c.kind === 'room'} />} name={titleOf(c)}
              line={c.lastText ? `${c.lastMine ? 'You: ' : c.kind === 'room' && c.lastBy ? `${c.lastBy.split(' ')[0]}: ` : ''}${c.lastText}` : c.kind === 'room' ? c.purpose || peopleCount(c.people) : 'Not started yet'}
              meta={<When at={c.lastAt} />} badge={c.unread ? <Badge label={`${c.unread} new`}>{c.unread > 99 ? '99+' : c.unread}</Badge> : null}
              strong={c.unread > 0} current={c.id === current} onClick={() => onOpen(c.id)} />
          ))}
        </List>
      ) : null}
      {!q && mine.length === 0 && listing.invitations.length === 0 ? <p className="msg-quiet">No conversations yet. Use + to start one.</p> : null}
      {q && people.length ? (
        <List label="Neighbors">
          {people.map((p) => <Row key={p.id} leading={<Av id={p.id} name={p.name} />} name={p.name} line={p.unit ? `Unit ${p.unit}` : null} onClick={() => onPerson(p.id)} />)}
        </List>
      ) : null}
      {rooms.length ? (
        <List label={q ? 'Open rooms' : 'Open rooms you could join'}>
          {rooms.map((r) => (
            <Row key={r.id} wrap leading={<Av id={r.id} name={r.name} room />} name={r.name} line={r.purpose || peopleCount(r.people)}>
              <Button variant="secondary" size="sm" onClick={() => onJoin(r.id)}>Join</Button>
            </Row>
          ))}
        </List>
      ) : null}
      {q && mine.length === 0 && people.length === 0 && rooms.length === 0 && found ? <p className="msg-quiet">No neighbors or rooms match.</p> : null}
    </Scroll>
  );
}

const EMPTY: Listing = { me: { id: '', name: '' }, conversations: [], invitations: [] };

export function Messages({ arrived, first }: { arrived: Listing | null; first: string | null }) {
  const router = useRouter();
  const [listing, setListing] = useState<Listing>(arrived ?? EMPTY);
  const [reached, setReached] = useState(arrived !== null);
  const [current, setCurrent] = useState<string | null>(first);
  const [panel, setPanel] = useState<Panel>('thread');
  const [conversation, setConversation] = useState<Conversation | null>(null);
  const [newAfter, setNewAfter] = useState<number | null>(null);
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
      void refreshUnread();
    }
  }, [refreshList]);

  // Coming back to the page finds it as it was drawn first; the address has the place it was left at.
  useEffect(() => {
    const left = new URLSearchParams(window.location.search).get('c');
    if (left && left !== first) {
      setCurrent(left);
      setInPane(true);
    }
  }, [first]);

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
    const stopHearing = hearChanges((what) => {
      void refreshList();
      if (what === currentRef.current) void refreshConversation(what);
    });
    document.addEventListener('visibilitychange', catchUp);
    const now = setInterval(catchUp, 60_000);
    void refreshList();
    return () => {
      stopHearing();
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
    if (id === current) void refreshConversation(id);
    else setCurrent(id);
  }
  function show(next: Panel): void {
    setPanel(next);
    setInPane(true);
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
      void refreshUnread();
      setTyped('');
      open(id);
    } else {
      void refreshList();
    }
  }
  async function decline(id: string): Promise<void> {
    await send(`${API}/conversations/${id}/decline`);
    void refreshList();
    void refreshUnread();
  }
  async function message(other: string): Promise<void> {
    const started = await ask<{ id: string }>(`${API}/direct`, { person: other });
    if (!started) return;
    await refreshList();
    setTyped('');
    open(started.id);
  }
  const seePerson = (id: string): void => router.push(`/neighbors/${id}`);

  const room = conversation?.kind === 'room';
  const toList = (): void => setInPane(false);
  let pane: ReactNode;
  if (panel === 'new-message') {
    pane = (
      <>
        <Bar onBack={toList} backLabel="Conversations" title="New message" />
        <Scroll key="s2"><NewMessage listing={listing} onNeighbor={(id) => void message(id)} onRoom={open} onJoin={(id) => void join(id)} onNewRoom={() => show('new-room')} /></Scroll>
      </>
    );
  } else if (panel === 'new-room') {
    pane = (
      <>
        <Bar backOn="always" backLabel="Back to the new message" onBack={() => show('new-message')} title="New room" />
        <Scroll key="s3"><NewRoom onStarted={(id) => { void refreshList(); open(id); }} /></Scroll>
      </>
    );
  } else if (panel === 'details' && conversation && room) {
    pane = (
      <>
        <Bar backOn="always" backLabel="Back to the room" onBack={() => setPanel('thread')} title="Room details" />
        <Scroll key="s5">
          <Details conversation={conversation} me={listing.me.id} onPerson={seePerson} onChanged={() => void refreshConversation(conversation.id)}
            onLeft={() => { setCurrent(null); setInPane(false); setPanel('thread'); void refreshList(); }} />
        </Scroll>
      </>
    );
  } else if (conversation) {
    const title = titleOf(conversation);
    const about = (): void => (room ? setPanel('details') : conversation.with ? seePerson(conversation.with.id) : undefined);
    pane = (
      <>
        <Bar onBack={toList} backLabel="Conversations" leading={<Av id={conversation.with?.id ?? conversation.id} name={title} room={room} />}
          title={title} kind={room ? 'place' : 'name'} line={room ? `${peopleCount(conversation.people.length)}${conversation.purpose ? ` · ${conversation.purpose}` : ''}` : null}
          onOpen={about} openLabel={`${title}, details`} />
        <Scroll className="msg-said" key={`thread-${conversation.id}`} ref={scroller}><Said conversation={conversation} newAfter={newAfter} onEarlier={() => void earlier()} /></Scroll>
        <Write key={`write-${conversation.id}`} to={title} onSend={say} />
      </>
    );
  } else {
    pane = current ? null : <Scrollwork className="msg-rest" tone="faint" line="Choose a conversation, or use + to start one." />;
  }

  return (
    <Split as="main" className="msg" show={inPane ? 'main' : 'side'} sideLabel="Conversations" mainLabel="Conversation" side={(
      <>
        <div className="msg-top">
          <h1 className="msg-title">Messages</h1>
          <IconButton icon={<IconPlus />} label="New message" tone="accent" onClick={() => show('new-message')} />
        </div>
        <Search className="msg-search" value={typed} onChange={(e) => setTyped(e.target.value)} label="Search conversations, neighbors and open rooms" />
        {reached ? null : <p className="msg-failed" role="alert">Messages can’t be reached right now.</p>}
        <Conversations listing={listing} current={panel === 'thread' ? current : null} typed={typed} found={found} onOpen={open} onJoin={(id) => void join(id)} onDecline={(id) => void decline(id)} onPerson={seePerson} />
      </>
    )}>
      {pane}
    </Split>
  );
}
