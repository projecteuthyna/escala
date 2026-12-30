'use client';

// The surveys there are, the suggestion box, and where it all came from, with a
// way to block a source that misuses the site and to remove what it sent.

import Link from 'next/link';
import { useCallback, useState } from 'react';
import { surveyHref } from '../../../admin';
import { type Overview, read, send } from '../../../api';
import { Act, Said, count, day, moment } from '../../../site/results';

const STATES = { draft: 'Draft', open: 'Open', closed: 'Closed' };

/** The overview as the page arrived with it, read again after each change. */
export function SurveysView({ arrived }: { arrived: Overview | null }) {
  const [overview, setOverview] = useState<Overview | null>(arrived);
  const reread = useCallback(async (): Promise<void> => setOverview(await read<Overview>('/api/results')), []);

  /** Changes something on the server, then reads the overview again. */
  async function change(path: string, ask?: string): Promise<void> {
    if (ask && !window.confirm(ask)) return;
    if ((await send(`/api/results/${path}`)) === null) await reread();
  }

  const r = overview;
  return (
    <main className="results adm-in">
      <h2 className="sv-display">Surveys</h2>
      <p className="sv-prose">
        {r === null ? 'The results can’t be read right now.'
          : `${count(r.surveys.length, 'survey', 'surveys')}, and ${count(r.notes.length, 'note', 'notes')} in the suggestion box.`}
      </p>
      {r ? (
        <>
          <section>
            <h3 className="es-eyebrow">Results</h3>
            <ul className="said">
              {r.surveys.length === 0 ? <li className="results-none">There are no surveys yet.</li> : r.surveys.map((s) => (
                <li key={s.slug}>
                  <p className="es-value--small">{STATES[s.state]} · {count(s.responses, 'response', 'responses')}</p>
                  <p className="said-line"><Link href={surveyHref(s.slug)} prefetch={false}>{s.title}</Link></p>
                </li>
              ))}
            </ul>
          </section>
          <section>
            <h3 className="es-eyebrow">The suggestion box</h3>
            <Said>
              {r.notes.map((n) => (
                <li key={n.id}>
                  <p className="es-value--small">{day(n.receivedOn)} · {n.page === '/' ? 'Home page' : <Link href={n.page} prefetch={false}>{n.page}</Link>}</p>
                  <p className="said-line">{n.note}</p>
                  <Act variant="quiet" act={() => change(`notes/${n.id}/remove`, 'Remove this note for good?')}>Remove</Act>
                </li>
              ))}
            </Said>
          </section>
          <section>
            <h3 className="es-eyebrow">Where it came from</h3>
            <p className="results-note">Each source is one network address, kept only as a code. Neighbors can share one. A source may send ten surveys and thirty notes a day; a blocked source can send nothing.</p>
            <div className="sources-wrap">
              <table className="sources">
                {r.sources.length === 0 ? <caption className="results-none">Nothing has been sent yet.</caption> : (
                  <>
                    <thead><tr>{['Source', 'First', 'Last', 'Surveys', 'Notes', 'Refused', ''].map((h) => <th key={h}>{h}</th>)}</tr></thead>
                    <tbody>
                      {r.sources.map((s) => (
                        <tr key={s.source} className={s.blocked ? 'is-blocked' : undefined}>
                          <td className="es-value">{s.source.slice(0, 8)}</td>
                          <td>{moment(s.firstAt)}</td>
                          <td>{moment(s.lastAt)}</td>
                          <td className="es-value">{s.surveys}</td>
                          <td className="es-value">{s.notes}</td>
                          <td className="es-value">{s.refused}</td>
                          <td>{s.blocked
                            ? <Act variant="secondary" act={() => change(`sources/${s.source}/unblock`)}>Unblock</Act>
                            : <Act variant="danger" act={() => change(`sources/${s.source}/block`)}>Block</Act>}</td>
                        </tr>
                      ))}
                    </tbody>
                  </>
                )}
              </table>
            </div>
          </section>
        </>
      ) : null}
    </main>
  );
}
