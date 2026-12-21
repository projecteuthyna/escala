// The survey's results, for the accounts allowed to see them: the counts,
// what was written, and where it came from, with a way to block a source
// that misuses the survey and to remove what it sent.

import { type ReactNode, useCallback, useEffect, useState } from 'react';
import { send } from './api';
import { Button } from '../design/components/index.js';
import { OTHER, USES, labelOf } from './questions';
import { Page, show, useMe } from './site/Page';

interface Tally { key: string; count: number }
interface Answers {
  id: string; receivedOn: string; wants: string; uses: string[]; usesOther: string;
  mattersMost: string; inTheWay: string; anythingElse: string;
}
interface Note { id: string; receivedOn: string; note: string }
interface Source { source: string; firstAt: string; lastAt: string; surveys: number; notes: number; refused: number; blocked: boolean }
interface Results {
  responses: number; accounts: number; uses: Tally[]; mattersMost: Tally[];
  answers: Answers[]; notes: Note[]; sources: Source[];
}

const day = (date: string): string =>
  new Date(`${date}T12:00:00`).toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
const moment = (at: string): string =>
  new Date(at).toLocaleString('en-US', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
const count = (n: number, one: string, many: string): string => `${n} ${n === 1 ? one : many}`;

/** A button that does one thing on the server, and waits while it does. */
function Act({ variant, children, act }: { variant: 'quiet' | 'secondary' | 'danger'; children: ReactNode; act: () => Promise<void> }) {
  const [busy, setBusy] = useState(false);
  return (
    <Button
      variant={variant} disabled={busy}
      onClick={() => {
        setBusy(true);
        void act().finally(() => setBusy(false));
      }}
    >{children}</Button>
  );
}

function TallyList({ tallies, of, every }: { tallies: Tally[]; of: number; every: string[] }) {
  const counts = new Map(tallies.map((t) => [t.key, t.count]));
  const keys = [...new Set([...tallies.map((t) => t.key), ...every])];
  return (
    <ol className="tally">
      {keys.length === 0 ? <li className="results-none">Nothing yet.</li> : keys.map((key) => {
        const n = counts.get(key) ?? 0;
        return (
          <li key={key}>
            <span className="tally-label">{labelOf(key)}</span>
            <span className="es-value tally-count">{n}</span>
            <span className="tally-bar" style={{ width: `${of > 0 ? Math.round((n / of) * 100) : 0}%` }} />
          </li>
        );
      })}
    </ol>
  );
}

function Said({ children }: { children: ReactNode[] }) {
  return <ul className="said">{children.length > 0 ? children : <li className="results-none">Nothing yet.</li>}</ul>;
}

function Line({ label, text }: { label: string; text: string }) {
  return text ? <p className="said-line"><span className="said-label">{label}</span>{text}</p> : null;
}

function ResultsPage() {
  const me = useMe();
  const [results, setResults] = useState<Results | null | undefined>(undefined);

  const read = useCallback(async (): Promise<void> => {
    try {
      const response = await fetch('/api/results', { headers: { accept: 'application/json' } });
      setResults(response.ok ? ((await response.json()) as Results) : null);
    } catch {
      setResults(null);
    }
  }, []);
  useEffect(() => {
    void read();
  }, [read]);

  /** Changes something on the server, then reads the results again. */
  async function change(path: string, ask?: string): Promise<void> {
    if (ask && !window.confirm(ask)) return;
    if ((await send(`/api/results/${path}`)) === null) await read();
  }

  const r = results;
  return (
    <Page me={me}>
      <main className="results">
        <h1 className="sv-display">Survey results</h1>
        <p className="sv-prose">
          {r === undefined ? 'Reading the results.' : r === null ? 'The results can’t be read right now.'
            : `${count(r.responses, 'response', 'responses')}, ${count(r.notes.length, 'note', 'notes')} in the suggestion box, and ${count(r.accounts, 'account', 'accounts')} whose owner has taken the survey.`}
        </p>
        {r ? (
          <>
            <section>
              <h2 className="es-eyebrow">Would use</h2>
              <TallyList tallies={r.uses} of={r.responses} every={USES.map(([key]) => key)} />
            </section>
            <section>
              <h2 className="es-eyebrow">Matters most</h2>
              <TallyList tallies={r.mattersMost} of={r.responses} every={[]} />
            </section>
            <section>
              <h2 className="es-eyebrow">What they want an app to do</h2>
              <Said>{r.answers.filter((a) => a.wants).map((a) => <li key={a.id}><p className="said-line">{a.wants}</p></li>)}</Said>
            </section>
            <section>
              <h2 className="es-eyebrow">Every response</h2>
              <Said>
                {r.answers.map((a) => {
                  const chose = [...a.uses.map(labelOf), ...(a.usesOther ? [`Something else: ${a.usesOther}`] : [])];
                  const most = a.mattersMost === OTHER ? a.usesOther : a.mattersMost ? labelOf(a.mattersMost) : '';
                  return (
                    <li key={a.id}>
                      <p className="es-value--small">{day(a.receivedOn)}</p>
                      <Line label="Wants" text={a.wants} />
                      <Line label="Would use" text={chose.join(' · ')} />
                      <Line label="Matters most" text={most} />
                      <Line label="In the way" text={a.inTheWay} />
                      <Line label="Anything else" text={a.anythingElse} />
                      <Act variant="quiet" act={() => change(`answers/${a.id}/remove`, 'Remove this response for good?')}>Remove</Act>
                    </li>
                  );
                })}
              </Said>
            </section>
            <section>
              <h2 className="es-eyebrow">The suggestion box</h2>
              <Said>
                {r.notes.map((n) => (
                  <li key={n.id}>
                    <p className="es-value--small">{day(n.receivedOn)}</p>
                    <p className="said-line">{n.note}</p>
                    <Act variant="quiet" act={() => change(`notes/${n.id}/remove`, 'Remove this note for good?')}>Remove</Act>
                  </li>
                ))}
              </Said>
            </section>
            <section>
              <h2 className="es-eyebrow">Where it came from</h2>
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
    </Page>
  );
}

show(<ResultsPage />);
