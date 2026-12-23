'use client';

// The directory: the members who chose to be listed, by name, with what each
// chose to show.

import Link from 'next/link';
import { useState } from 'react';
// Named by its own file: the components' type declarations leave the icons out.
import { IconSearch } from '../../../design/components/Icons.jsx';
import type { Entry } from '../../membership';
import { hueOf, initials } from '../../messages';
import { count } from '../../site/results';

export function Directory({ arrived }: { arrived: Entry[] | null }) {
  const [typed, setTyped] = useState('');
  if (arrived === null) {
    return <main className="directory"><h1 className="sv-display">Directory</h1><p className="sv-prose">The directory can’t be read right now.</p></main>;
  }
  const wanted = typed.trim().toLowerCase();
  const shown = wanted ? arrived.filter((entry) => `${entry.name} ${entry.unit}`.toLowerCase().includes(wanted)) : arrived;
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
            <span aria-hidden="true" className={`msg-av msg-av-${hueOf(entry.id)}`}>{initials(entry.name)}</span>
            <div>
              <p className="directory-name">{entry.name}</p>
              {entry.unit || entry.email ? (
                <p className="es-value--small">
                  {entry.unit ? `Unit ${entry.unit}` : null}{entry.unit && entry.email ? ' · ' : null}
                  {entry.email ? <a href={`mailto:${entry.email}`}>{entry.email}</a> : null}
                </p>
              ) : null}
            </div>
            {entry.mine ? <Link href="/profile" prefetch={false}>Edit</Link> : null}
          </li>
        ))}
      </ul>
      {wanted && shown.length === 0 ? <p className="results-none">Nobody listed matches “{typed.trim()}”.</p> : null}
    </main>
  );
}
