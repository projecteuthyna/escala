'use client';

// The home page: a question answered with one press, the rooms, the suggestion
// box, something good to know, and the next dates in Governance.

import Link from 'next/link';
import { type ReactNode, useEffect, useRef, useState } from 'react';
import { type HomeQuestion, send } from '../api';
import { IconPlus } from '../../design/components/Icons.jsx';
import { Button, Composer, DateCard, Scrollwork, Sheet } from '../../design/components/index.js';
import { type Listed, lineOf, meetingHref, monthOf, nameOf } from '../meetings';
import { type SignUpLink, createPath, joinPath, longDay, signInPath } from '../membership';
import { type StandingRoom, ask } from '../messages';
import { Av } from '../site/People';

/** Someone not signed in, someone who hasn't entered an invitation code, or a member. */
export type Who = 'out' | 'unfinished' | 'member';

const SUGGEST = 'What would make living at Escala better?';

/** `title` is on the sheet where the box is on the cover. */
function SuggestionBox({ title }: { title?: string }) {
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
    <Sheet as="div" title={title} className="home-box es-marble">
      {title ? null : <p className="home-ask"><label htmlFor="note">{SUGGEST}</label></p>}
      <Composer
        id="note" maxLength={4000} placeholder="Write a note." onSend={post} onChange={() => { setProblem(''); setSent(false); }}
        note={<span role="status" className={sent ? 'home-sent' : undefined}>{sent ? 'Your note is in.' : 'Notes are anonymous.'}</span>}
      />
      {problem ? <p className="home-failed" role="alert">{problem}</p> : null}
    </Sheet>
  );
}

/** The link a member passes to a neighbor, made when it is asked for. */
function PassOn() {
  const [link, setLink] = useState<SignUpLink | null>(null);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const [copied, setCopied] = useState(false);
  if (!link) {
    return (
      <>
        <Button size="lg" shape="pill" block disabled={busy} onClick={async () => {
          setBusy(true);
          const made = await ask<SignUpLink>('/api/membership/link', {});
          setLink(made);
          setFailed(!made);
          setBusy(false);
        }}>Get a sign-up link</Button>
        {failed ? <p className="home-failed" role="alert">There’s no link right now. Try again later.</p> : null}
      </>
    );
  }
  const address = `${window.location.origin}${joinPath(link.code)}`;
  return (
    <>
      <div className="home-link">
        <span>{address.replace(/^https?:\/\//, '')}</span>
        <Button shape="pill" onClick={() => void navigator.clipboard.writeText(address).then(() => setCopied(true), () => setCopied(false))}>{copied ? 'Copied' : 'Copy'}</Button>
      </div>
      <p className="home-quiet" role="status">Good through {longDay(link.expiresOn)}, for {['', 'one person', 'two people', 'three people', 'four people', 'five people', 'up to six people'][link.left] ?? `${link.left} people`}.</p>
    </>
  );
}

/** What someone who has answered can do next. `pick` is their answer, known only until they leave the page. */
function Next({ who, pick }: { who: Who; pick: string | null }) {
  const none = pick === 'none-yet';
  let way: ReactNode;
  if (who === 'out') {
    way = (
      <>
        <Button size="lg" shape="pill" block href={signInPath('/')}>Sign in</Button>
        <p className="home-quiet">New here? <Button variant="link" href={createPath('/')}>Create an account</Button></p>
      </>
    );
  } else if (who === 'unfinished') {
    way = <Button size="lg" shape="pill" block href={createPath('/')}>Finish signing up</Button>;
  } else {
    way = none ? <Button size="lg" shape="pill" block href="#rooms">See the rooms</Button> : <PassOn />;
  }
  return (
    <div className="home-next">
      <h3>{none ? 'Meet a few.' : pick ? 'Bring one along.' : 'Bring a neighbor.'}</h3>
      {way}
    </div>
  );
}

function QuestionBox({ asked, who }: { asked: HomeQuestion; who: Who }) {
  const [question, setQuestion] = useState(asked);
  const [pick, setPick] = useState<string | null>(null);
  const [problem, setProblem] = useState('');
  const [busy, setBusy] = useState(false);
  const after = useRef<HTMLDivElement>(null);
  // The answer that was pressed is gone from the page, so what replaced it is read next.
  useEffect(() => { if (pick) after.current?.focus(); }, [pick]);

  async function answer(id: string): Promise<void> {
    if (busy) return;
    setBusy(true);
    const now = await ask<HomeQuestion>(`/api/question/${question.slug}`, { pick: id });
    setBusy(false);
    setProblem(now ? '' : 'Your answer didn’t go through. Try again in a moment.');
    if (!now) return;
    setQuestion(now);
    setPick(id);
  }

  if (!question.taken) {
    return (
      <Sheet as="div" className="home-box es-marble">
        <div className="home-picks" role="group" aria-labelledby="question">
          {question.options.map((o) => <button key={o.id} type="button" disabled={busy} onClick={() => void answer(o.id)}>{o.label}</button>)}
        </div>
        <p className="home-quiet">Answers are anonymous.</p>
        {problem ? <p className="home-failed" role="alert">{problem}</p> : null}
      </Sheet>
    );
  }
  const total = question.counts?.reduce((sum, c) => sum + c.count, 0) ?? 0;
  return (
    <Sheet as="div" className="home-box es-marble">
      <div ref={after} tabIndex={-1} className="home-after">
        <h2>{question.counts ? 'Here’s how we answered.' : 'Your answer is in.'}</h2>
        {question.counts ? (
          <ul className="home-bars">
            {question.counts.map((c) => (
              <li key={c.key} className={c.key === pick ? 'home-mine' : undefined}>
                <span>{question.options.find((o) => o.id === c.key)?.label}<b>{c.count}</b></span>
                <i style={{ width: `${(c.count / total) * 100}%` }} />
              </li>
            ))}
          </ul>
        ) : <p>We’ll show everyone’s at {question.shownAt} answers.</p>}
      </div>
      <Next who={who} pick={pick} />
    </Sheet>
  );
}

/** `soon` is the dates to show, the nearest first. With no question, the suggestion box is on the cover. */
export function Home({ who, question, rooms, soon, now }: { who: Who; question: HomeQuestion | null; rooms: StandingRoom[]; soon: Listed[]; now: Date }) {
  return (
    <main className="home">
      <div className="home-cover es-cobalt">
        <div className="home-say">
          <h1 id="question">{question ? question.ask : <label htmlFor="note">{SUGGEST}</label>}</h1>
        </div>
        <div className="home-aside">
          <Scrollwork className="home-scrollwork" part="top" tone="pale" width={260} />
          {question ? <QuestionBox asked={question} who={who} /> : <SuggestionBox title="The suggestion box is open." />}
        </div>
      </div>
      <div className="home-under">
        <section id="rooms" aria-labelledby="rooms-title">
          <h2 id="rooms-title">Rooms</h2>
          <ul className="home-three">
            {rooms.map((r) => (
              <li key={r.id}>
                <Link className="home-room" href={r.in ? `/messages?c=${r.id}` : `/rooms/${r.id}`} prefetch={false}>
                  <Av id={r.id} name={r.name} room /><span><b>{r.name}</b><small>{r.purpose}</small></span>
                </Link>
              </li>
            ))}
            <li>
              <Link className="home-room" href="/messages?new=room" prefetch={false}>
                <span className="home-plus"><IconPlus /></span><span><b>Start a room</b><small>Wine, walking, dogs, bridge</small></span>
              </Link>
            </li>
          </ul>
        </section>
        <div className={question ? 'home-two' : undefined}>
          {question ? <section aria-labelledby="box"><h2 id="box">The suggestion box is open.</h2><SuggestionBox /></section> : null}
          <section aria-labelledby="know">
            <h2 id="know">Good to know</h2>
            <Sheet as="div" className="home-know">
              <h3>You can go to a Board meeting on Zoom.</h3>
              <p>The dates are on the calendar here, with the link once you’re signed in.</p>
            </Sheet>
          </section>
        </div>
        {soon.length > 0 ? (
          <section aria-labelledby="soon">
            <h2 id="soon">Coming up</h2>
            <ul className="home-three">
              {soon.map((each) => (
                <li key={each.date}>
                  <DateCard href={meetingHref(each.date)} month={monthOf(each.date)} day={Number(each.date.slice(8))} title={nameOf(each.kind)} line={lineOf(each, now)} />
                </li>
              ))}
            </ul>
          </section>
        ) : null}
      </div>
    </main>
  );
}
