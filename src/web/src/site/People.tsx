'use client';

// People and rooms as they stand in a list, and choosing among neighbors.

import { type ReactNode, useEffect, useState } from 'react';
import { read } from '../api';
import { Avatar, Chip, Field, List, Row } from '../../design/components/index.js';
import { NotHereYet } from './SignUpLink';
import { type Found, type FoundPerson, type Person, hueOf, initials } from '../messages';

/** A person is round, with their initials; a room is a tile. */
export function Av({ id, name, room = false, size }: { id: string; name: string; room?: boolean; size?: 'xs' | 'sm' | 'lg' }) {
  return room
    ? <Avatar name={name} shape="tile" hue={hueOf(id)} size={size} />
    : <Avatar name={name} mark={initials(name)} hue={hueOf(id)} size={size} />;
}

/** Finds neighbors by name or unit, and keeps the ones chosen. */
export function PeoplePicker({ chosen, onChange, label, without = [], autoFocus = false }: {
  chosen: Person[]; onChange: (people: Person[]) => void; label: ReactNode; without?: string[]; autoFocus?: boolean;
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
      void read<Found>(`/api/messages/find?q=${encodeURIComponent(q)}`).then((now) => {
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
        label={label} value={typed} onChange={(e) => setTyped(e.target.value)} placeholder={chosen.length ? '' : 'Name or unit'} autoComplete="off" autoFocus={autoFocus}
        before={chosen.map((p) => (
          <Chip key={p.id} leading={<Av id={p.id} name={p.name} size="xs" />} removeLabel={`Remove ${p.name}`} onRemove={() => onChange(chosen.filter((c) => c.id !== p.id))}>{p.name}</Chip>
        ))}
      />
      {typed.trim() && offered.length === 0 ? <p className="msg-fine">No neighbors match.</p> : null}
      {typed.trim() ? (
        <List className="msg-picks">
          {offered.map((p) => (
            <Row key={p.id} leading={<Av id={p.id} name={p.name} />} name={p.name} line={p.unit ? `Unit ${p.unit}` : null} onClick={() => { onChange([...chosen, p]); setTyped(''); }} />
          ))}
          <NotHereYet key="link" then="Once they’ve joined and turned on Messages, you can invite them here." />
        </List>
      ) : null}
    </div>
  );
}
