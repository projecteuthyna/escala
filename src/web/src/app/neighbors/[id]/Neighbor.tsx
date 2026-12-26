'use client';

// A neighbor's profile, with the way to write to them, and the rooms both are
// in. Blocking them is in the menu.

import { useRouter } from 'next/navigation';
import { useState } from 'react';
import { send } from '../../../api';
import { IconMail, IconPhone } from '../../../../design/components/Icons.jsx';
import { Avatar, Button, IconButton, List, Menu, MenuItem, Row } from '../../../../design/components/index.js';
import { type Card, ask, tileMark } from '../../../messages';
import { Cover, DoorGlyph, MoreGlyph, ProfileTop } from '../../../site/Profile';

export function Neighbor({ arrived: card }: { arrived: Card }) {
  const router = useRouter();
  const [blocked, setBlocked] = useState(card.blocked);
  const [failed, setFailed] = useState(false);
  const firstName = card.name.trim().split(/\s+/)[0];

  async function message(): Promise<void> {
    setFailed(false);
    const started = await ask<{ id: string }>('/api/messages/direct', { person: card.id });
    if (started) router.push(`/messages?c=${started.id}`);
    else setFailed(true);
  }
  async function block(on: boolean): Promise<void> {
    setFailed(false);
    if ((await send(`/api/messages/people/${card.id}/${on ? 'block' : 'unblock'}`)) === null) setBlocked(on);
    else setFailed(true);
  }

  return (
    <main className="pf">
      <Cover />
      <div className="pf-in">
        <ProfileTop id={card.id} name={card.name}>
          {blocked ? <Button variant="secondary" onClick={() => void block(false)}>Unblock</Button> : (
            <>
              <Button onClick={() => void message()}>Message</Button>
              <Menu button={<IconButton icon={<MoreGlyph />} label="More" />}>
                <MenuItem title={`Block ${firstName}`} line="You won’t see what they write. They aren’t told." onSelect={() => void block(true)} />
              </Menu>
            </>
          )}
        </ProfileTop>
        <h1>{card.name}</h1>
        {card.about ? <p className="pf-about">{card.about}</p> : null}
        {blocked ? <p className="pf-about" role="status">You’ve blocked {firstName}. You don’t see what they write, and they aren’t told.</p> : null}
        {failed ? <p className="box-failed" role="alert">That didn’t work. Try again in a moment.</p> : null}
        {card.unit || card.email || card.phone ? (
          <ul className="pf-facts">
            {card.unit ? <li><DoorGlyph /><span>Unit {card.unit}</span></li> : null}
            {card.email ? <li><IconMail size={22} /><a href={`mailto:${card.email}`}>{card.email}</a></li> : null}
            {card.phone ? <li><IconPhone size={22} /><a href={`tel:${card.phone.replace(/[^+\d]/g, '')}`}>{card.phone}</a></li> : null}
          </ul>
        ) : null}
        {card.rooms.length ? (
          <section className="pf-rooms">
            <h2>Rooms you’re both in</h2>
            <List>
              {card.rooms.map((r) => (
                <Row key={r.id} leading={<Avatar name={r.name} shape="tile" mark={tileMark(r.name)} />} name={r.name} line={r.purpose || null} go onClick={() => router.push(`/messages?c=${r.id}`)} />
              ))}
            </List>
          </section>
        ) : null}
      </div>
    </main>
  );
}
