'use client';

// The home page: the suggestion box, always, and the next dates in Governance.

import { useState } from 'react';
import { send } from '../api';
import { Composer, DateCard, Scrollwork, Sheet } from '../../design/components/index.js';
import { type Listed, lineOf, meetingHref, monthOf, nameOf } from '../meetings';

function SuggestionBox() {
  const [sent, setSent] = useState(false);
  const [problem, setProblem] = useState('');

  /** A note that didn't go in stays in the box. */
  async function post(text: string): Promise<boolean> {
    const status = await send('/api/notes', { note: text });
    setSent(status === null);
    setProblem(status === null ? '' : status === 429 ? 'The box has had a lot from here today. Try again tomorrow.' : 'Your note didn’t go through. Try again in a moment.');
    return status === null;
  }

  return (
    <Sheet as="div" title="The suggestion box is open." className="home-box es-marble">
      <Composer
        id="note" maxLength={4000} placeholder="Write a note." onSend={post} onChange={() => { setProblem(''); setSent(false); }}
        note={<span role="status" className={sent ? 'home-sent' : undefined}>{sent ? 'Your note is in.' : 'Notes are anonymous.'}</span>}
      />
      {problem ? <p className="home-failed" role="alert">{problem}</p> : null}
    </Sheet>
  );
}

/** `soon` is the dates to show, the nearest first. */
export function Home({ soon, now }: { soon: Listed[]; now: Date }) {
  return (
    <main className="home">
      <div className="home-cover es-cobalt">
        <div className="home-say">
          <h1><label htmlFor="note">What would make living at Escala better?</label></h1>
          <p>Write as often as you like.</p>
        </div>
        <div className="home-aside">
          <Scrollwork className="home-scrollwork" part="top" tone="pale" width={260} />
          <SuggestionBox />
        </div>
      </div>
      {soon.length > 0 ? (
        <section className="home-soon" aria-labelledby="soon">
          <h2 id="soon">Coming up</h2>
          <ul>
            {soon.map((each) => (
              <li key={each.date}>
                <DateCard href={meetingHref(each.date)} month={monthOf(each.date)} day={Number(each.date.slice(8))} title={nameOf(each.kind)} line={lineOf(each, now)} />
              </li>
            ))}
          </ul>
        </section>
      ) : null}
    </main>
  );
}
