'use client';

// Everyone with an account in Entra or a membership here, in one list.

import { useState } from 'react';
import { type People, type Person, SIGNS_IN_WITH, type Standing, emailOf, found, nameOf, outOfStep, personHref, standingOf } from '../../../admin';
import { send } from '../../../api';
import type { Change } from '../../../membership';
import { hueOf } from '../../../messages';
import { Avatar, List, Row, Search, Tabs } from '../../../../design/components/index.js';
import { Act, count, dayOf, moment } from '../../../site/results';

const STANDS = { member: 'Member', waiting: 'Waiting', none: 'Not a member' };

/** Names and units that members changed, until they have been seen. */
function Changes({ arrived }: { arrived: Change[] }) {
  const [changes, setChanges] = useState(arrived);
  if (changes.length === 0) return null;
  return (
    <section className="kept-changes" aria-labelledby="kept-changes">
      <h3 className="es-eyebrow" id="kept-changes">Changed</h3>
      <ul>
        {changes.map((change) => (
          <li key={change.id}>
            <p>
              <b>{change.what === 'name' ? change.became : change.name}</b>{' '}
              {change.what === 'name' ? `changed their name from ${change.was}`
                : change.was ? `changed their unit from ${change.was} to ${change.became || 'none'}` : `set their unit to ${change.became}`}
              <span className="es-value--small"> · {moment(change.at)}</span>
            </p>
            <Act variant="quiet" act={async () => {
              if ((await send(`/api/membership/kept/changes/${change.id}/seen`, {})) === null) setChanges((all) => all.filter((c) => c.id !== change.id));
            }}>Seen</Act>
          </li>
        ))}
      </ul>
    </section>
  );
}

function lineOf(person: Person, people: People): string {
  const { account, membership } = person;
  const wrong = outOfStep(person, people.directory);
  if (wrong) return wrong;
  return [
    emailOf(person) === nameOf(person) ? '' : emailOf(person),
    membership?.unit ? `Unit ${membership.unit}` : '',
    account ? SIGNS_IN_WITH[account.signsInWith] : '',
  ].filter(Boolean).join(' · ');
}

export function PeopleList({ people, changes }: { people: People | null; changes: Change[] }) {
  const [asked, setAsked] = useState('');
  const [only, setOnly] = useState<'all' | Standing>('all');
  if (people === null) {
    return <main className="adm"><h2 className="sv-display">People</h2><p className="sv-prose">The people can’t be read right now.</p></main>;
  }
  const all = people.everyone;
  const of = (standing: Standing): number => all.filter((p) => standingOf(p) === standing).length;
  const shown = found(all, asked, only);
  return (
    <main className="adm">
      <h2 className="sv-display">People</h2>
      {people.directory === 'ok' ? null : (
        <p className="adm-note" role="status">
          {people.directory === 'refused'
            ? 'The site isn’t allowed to read the accounts in Entra yet, so only people with a membership are here.'
            : 'Entra didn’t answer, so only people with a membership are here.'}
        </p>
      )}
      <Changes arrived={changes} />
      <Search className="adm-search" label="Find someone" placeholder="Name, email or unit" value={asked} onChange={(event) => setAsked(event.target.value)} />
      <Tabs label="Show" value={only} onChange={(value) => setOnly(value as typeof only)} tabs={[
        { value: 'all', label: 'Everyone', count: all.length }, { value: 'member', label: 'Members', count: of('member') },
        { value: 'none', label: 'Not members', count: of('none') }, { value: 'waiting', label: 'Waiting', count: of('waiting') },
      ]} />
      {shown.length === 0 ? <p className="results-none">Nobody here.</p> : (
        <List card>
          {shown.map((person) => (
            <Row key={person.id} href={personHref(person.id)} go leading={<Avatar name={nameOf(person)} hue={hueOf(person.id)} />} name={nameOf(person)} line={lineOf(person, people)}
              note={(
                <span className="adm-ends-row">
                  <span className={`adm-stands adm-stands--${standingOf(person)}`}>{STANDS[standingOf(person)]}{person.account?.admin ? ' · Admin' : ''}</span>
                  {person.account && !person.account.enabled ? <span className="adm-off">Turned off in Entra</span>
                    : person.account?.lastSignInAt ? <span className="adm-when">Signed in {dayOf(person.account.lastSignInAt)}</span> : null}
                </span>
              )} />
          ))}
        </List>
      )}
      <p className="results-note">{count(shown.length, 'person', 'people')}, the newest first.</p>
    </main>
  );
}
