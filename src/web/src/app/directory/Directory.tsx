'use client';

// The directory: the members who chose to be listed, by name, with what each
// chose to show.

import Link from 'next/link';
import { useState } from 'react';
// Named by its own file: the components' type declarations leave the icons out.
import { IconSearch } from '../../../design/components/Icons.jsx';
import { Person } from '../../../design/components/index.js';
import type { Entry } from '../../membership';
import { hueOf } from '../../messages';
import { count } from '../../site/results';

export function Directory({ arrived }: { arrived: Entry[] | null }) {
  const [typed, setTyped] = useState('');
  if (arrived === null) {
    return <main className="directory"><h1 className="sv-display">Directory</h1><p className="sv-prose">The directory can’t be read right now.</p></main>;
  }
  const wanted = typed.trim().toLowerCase();
  const shown = wanted ? arrived.filter((entry) => `${entry.name} ${entry.unit} ${entry.about}`.toLowerCase().includes(wanted)) : arrived;
  const listed = arrived.some((entry) => entry.mine);

  return (
    <main className="directory">
      <h1 className="sv-display">Directory</h1>
      <p className="es-value--small">{count(arrived.length, 'neighbor', 'neighbors')}</p>
      {listed ? null : <p className="directory-me">You’re not listed. <Link href="/profile" prefetch={false}>Change that in your profile.</Link></p>}
      {arrived.length > 0 ? (
        <label className="msg-search">
          <IconSearch size={16} />
          <input type="search" placeholder="Search" aria-label="Search the directory" value={typed} onChange={(event) => setTyped(event.target.value)} />
        </label>
      ) : null}
      <ul>
        {shown.map((entry) => (
          <li key={entry.id}>
            <Person
              name={entry.name} hue={hueOf(entry.id)} line={entry.about} unit={entry.unit}
              contact={[entry.email ? <a key="email" href={`mailto:${entry.email}`}>{entry.email}</a> : null, entry.phone ? <a key="phone" href={`tel:${entry.phone.replace(/[^+\d]/g, '')}`}>{entry.phone}</a> : null]}
            >
              {entry.mine ? <Link href="/profile" prefetch={false}>Edit</Link> : null}
            </Person>
          </li>
        ))}
      </ul>
      {wanted && shown.length === 0 ? <p className="results-none">Nobody listed matches “{typed.trim()}”.</p> : null}
    </main>
  );
}
