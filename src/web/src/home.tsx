// The home page: the way in to the survey, or, for someone who has taken it,
// the suggestion box.

import { useEffect, useState } from 'react';
import { send, surveyTaken } from './api';
import { Composer } from '../design/components/index.js';
import { Page, Scrollwork, show, useMe } from './site/Page';

interface Sent { id: number; at: string; text: string }

function SuggestionBox() {
  const [sent, setSent] = useState<Sent[]>([]);
  const [problem, setProblem] = useState('');

  /** A note that went in joins the list under the box: the proof that it landed. One that didn't stays in the box. */
  async function post(text: string): Promise<boolean> {
    const status = await send('/api/notes', { note: text });
    if (status === null) {
      const at = new Date().toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
      setSent((before) => [{ id: before.length, at, text }, ...before]);
      setProblem('');
      return true;
    }
    setProblem(status === 429 ? 'The box has had a lot from here today. Try again tomorrow.' : 'Your note didn’t go through. Try again in a moment.');
    return false;
  }

  return (
    <div className="welcome-text">
      <h1><label htmlFor="note">The suggestion box is open.</label></h1>
      <p>Anything more to say about an app for Escala residents? Write as often as you like.</p>
      <div className="box">
        <Composer
          id="note" maxLength={4000} placeholder="What should an app for Escala do?" note="Notes are anonymous."
          onSend={post} onChange={() => setProblem('')}
        />
        {problem ? <p className="box-failed" role="alert">{problem}</p> : null}
        {sent.length > 0 ? (
          <section className="sent" aria-labelledby="sent-title">
            <div className="sent-head">
              <p className="es-eyebrow" id="sent-title">Sent this visit</p>
              <p className="sent-status" role="status">Your note is in.</p>
            </div>
            <ol>
              {sent.map((note) => (
                <li key={note.id}>
                  <p className="es-value--small sent-when">{note.at}</p>
                  <p className="sent-text">{note.text}</p>
                </li>
              ))}
            </ol>
          </section>
        ) : null}
      </div>
    </div>
  );
}

function Home() {
  const me = useMe();
  // Which welcome it is waits on the server: until it has said, the words hold their place unseen.
  const [taken, setTaken] = useState<boolean | undefined>(undefined);
  useEffect(() => {
    void surveyTaken().then(setTaken);
  }, []);

  return (
    <Page me={me}>
      <main className="welcome">
        <Scrollwork at="top" />
        {taken ? <SuggestionBox /> : (
          <div className="welcome-text" style={taken === undefined ? { visibility: 'hidden' } : undefined}>
            <h1>An app for Escala residents?</h1>
            <p><a href="/survey">Take the three-minute survey.</a></p>
          </div>
        )}
        <Scrollwork at="bottom" />
      </main>
    </Page>
  );
}

show(<Home />);
