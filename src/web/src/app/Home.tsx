'use client';

// The home page: the suggestion box, always, and under it the way to the surveys.

import Link from 'next/link';
import { useState } from 'react';
import { send } from '../api';
import { Composer } from '../../design/components/index.js';
import { Scrollwork } from '../site/Page';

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
      <p>What would make living at Escala better? Write as often as you like.</p>
      <div className="box">
        <Composer
          id="note" maxLength={4000} placeholder="Write a note." note="Notes are anonymous."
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
      <p className="welcome-more"><Link href="/surveys" prefetch={false}>See the surveys</Link></p>
    </div>
  );
}

export function Welcome() {
  return (
    <main className="welcome">
      <Scrollwork at="top" />
      <SuggestionBox />
      <Scrollwork at="bottom" />
    </main>
  );
}
