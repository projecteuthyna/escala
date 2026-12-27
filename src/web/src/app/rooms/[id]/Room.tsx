'use client';

// A room's page, made as a neighbor's profile is: what it is for, the way to
// write in it or come into it, and who is there. Its owner changes its name
// and what it is for in place.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { send } from '../../../api';
import { IconUsers } from '../../../../design/components/Icons.jsx';
import { Button, IconButton, List, Menu, MenuItem, Row } from '../../../../design/components/index.js';
import { type Person, type RoomPage, peopleCount } from '../../../messages';
import { Av, PeoplePicker } from '../../../site/People';
import { Cover, DoorGlyph, MoreGlyph, ProfileTop } from '../../../site/Profile';
import { refreshUnread } from '../../../site/unread';

type Doing = 'reading' | 'editing' | 'inviting' | 'leaving';

export function Room({ arrived: room, me }: { arrived: RoomPage; me: string }) {
  const router = useRouter();
  const api = `/api/messages/conversations/${room.id}`;
  const [kept, setKept] = useState({ name: room.name, purpose: room.purpose });
  const [words, setWords] = useState(kept);
  const [doing, setDoing] = useState<Doing>('reading');
  // Which line the typing starts on.
  const [begin, setBegin] = useState<'name' | 'purpose'>('name');
  const [asking, setAsking] = useState<Person[]>([]);
  const [asked, setAsked] = useState(false);
  const [failed, setFailed] = useState('');
  const [busy, setBusy] = useState(false);

  const isIn = room.role !== '';
  const owner = room.role === 'owner';
  const mayInvite = isIn && (room.open || owner);
  const editing = doing === 'editing';

  function turnTo(next: Doing): void {
    setDoing(next);
    setFailed('');
    setAsked(false);
  }
  function edit(line: 'name' | 'purpose'): void {
    setWords(kept);
    setBegin(line);
    turnTo('editing');
  }
  /** Does one thing at a time, and says so when it doesn't go through. */
  async function act(path: string, body: unknown, done: () => void): Promise<void> {
    if (busy) return;
    setBusy(true);
    setFailed('');
    const status = await send(path, body);
    setBusy(false);
    if (status === null) done();
    else setFailed('That didn’t work. Try again in a moment.');
  }
  const toConversation = (): void => router.push(`/messages?c=${room.id}`);
  const join = (): Promise<void> => act(`${api}/join`, {}, toConversation);
  const goBack = (): void => {
    void refreshUnread();
    router.push('/messages');
  };
  function keep(event: FormEvent): void {
    event.preventDefault();
    const now = { name: words.name.trim(), purpose: words.purpose.trim() };
    if (!editing || !now.name) return;
    void act(`/api/messages/rooms/${room.id}`, now, () => {
      setKept(now);
      turnTo('reading');
      router.refresh();
    });
  }
  const invite = (): Promise<void> => act(`${api}/invite`, { people: asking.map((p) => p.id) }, () => {
    setAsking([]);
    turnTo('reading');
    setAsked(true);
  });

  return (
    <main className="pf pf-room">
      <Cover />
      <div className="pf-in">
        <form onSubmit={keep}>
          <ProfileTop room id={room.id} name={(editing ? words.name.trim() : '') || kept.name}>
            {editing ? (
              <>
                <Button key="cancel" variant="quiet" disabled={busy} onClick={() => turnTo('reading')}>Cancel</Button>
                <Button key="save" type="submit" disabled={busy || !words.name.trim()}>Save</Button>
              </>
            ) : isIn ? (
              <>
                <Button key="message" onClick={toConversation}>Message</Button>
                {mayInvite ? <Button key="invite" variant="secondary" onClick={() => turnTo('inviting')}>Invite</Button> : null}
                <Menu key="more" button={<IconButton icon={<MoreGlyph />} label="More" />}>
                  {owner ? <MenuItem title="Edit room" line="Its name, and what it’s for" onSelect={() => edit('name')} /> : null}
                  <MenuItem title="Leave room" line="The room isn’t told." onSelect={() => turnTo('leaving')} />
                </Menu>
              </>
            ) : (
              <>
                <Button key="join" disabled={busy} onClick={() => void join()}>Join</Button>
                {room.invitedBy ? <Button key="decline" variant="quiet" disabled={busy} onClick={() => void act(`${api}/decline`, {}, goBack)}>Decline</Button> : null}
              </>
            )}
          </ProfileTop>
          {editing ? (
            <>
              <input type="text" className="pf-name" aria-label="Name" placeholder="The room’s name" maxLength={60} required autoComplete="off" autoFocus={begin === 'name'}
                value={words.name} onChange={(event) => setWords({ ...words, name: event.target.value })} />
              <input type="text" className="pf-line" aria-label="What it’s for" placeholder="What it’s for" maxLength={140} autoComplete="off" autoFocus={begin === 'purpose'}
                value={words.purpose} onChange={(event) => setWords({ ...words, purpose: event.target.value })} />
            </>
          ) : (
            <>
              <h1>{kept.name}</h1>
              {kept.purpose ? <p className="pf-about">{kept.purpose}</p>
                : owner ? <p className="pf-about"><button type="button" className="pf-add" onClick={() => edit('purpose')}>Add what it’s for</button></p> : null}
            </>
          )}
        </form>
        {failed ? <p className="box-failed" role="alert">{failed}</p> : null}
        {doing === 'leaving' ? (
          <section className="pf-ask" aria-label="Leave room">
            <p>{room.count === 1 && !room.standing ? `You’re the only one in ${kept.name}. If you leave, the room and everything said in it are gone.` : room.open ? `Leave ${kept.name}? You can join again whenever you like.` : `Leave ${kept.name}? You’d need a new invitation to come back.`}</p>
            <Button variant="quiet" disabled={busy} onClick={() => turnTo('reading')}>Stay</Button>
            <Button variant="danger" disabled={busy} onClick={() => void act(`${api}/leave`, {}, goBack)}>Leave</Button>
          </section>
        ) : null}
        {doing === 'inviting' ? (
          <section className="pf-invite">
            <PeoplePicker label="Invite neighbors" autoFocus chosen={asking} onChange={setAsking} without={room.people.map((p) => p.id)} />
            <div className="pf-invite-acts">
              <Button variant="quiet" disabled={busy} onClick={() => { setAsking([]); turnTo('reading'); }}>Cancel</Button>
              <Button disabled={busy || asking.length === 0} onClick={() => void invite()}>{asking.length > 1 ? `Send ${asking.length} invitations` : 'Send the invitation'}</Button>
            </div>
          </section>
        ) : null}
        {asked ? <p className="pf-told" role="status">Invited. They join if they accept.</p> : null}
        <ul className="pf-facts">
          {!isIn && room.invitedBy ? <li><IconUsers size={22} /><span>{room.invitedBy} invited you</span></li> : null}
          <li><DoorGlyph /><span>{room.open ? 'Open to any resident. Anyone who joins can read what was said before.' : 'By invitation. People who join read only what is said after they come in.'}</span></li>
          {isIn || room.count === 0 ? null : <li><IconUsers size={22} /><span>{peopleCount(room.count)}</span></li>}
        </ul>
        {isIn ? (
          <section className="pf-rooms">
            <h2>{peopleCount(room.people.length)}</h2>
            <List>
              {room.people.map((p) => (
                <Row key={p.id} leading={<Av id={p.id} name={p.name} />} name={p.id === me ? `${p.name} (you)` : p.name} note={p.role === 'owner' ? 'Owner' : null}
                  go onClick={() => router.push(p.id === me ? '/profile' : `/neighbors/${p.id}`)} />
              ))}
            </List>
          </section>
        ) : null}
      </div>
    </main>
  );
}
