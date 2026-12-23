'use client';

// Becoming a member: what someone who is not one yet finds at a page that is
// for members. One address, and on it the one next step: choose how to
// confirm, say who you are, wait, or enter your code.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { send } from '../api';
import { Button } from '../../design/components/index.js';
// Named by their own file: the components' type declarations leave the icons out.
import { IconArrowRight, IconChevronRight } from '../../design/components/Icons.jsx';
import { type Mine, longDay } from '../membership';
import { Scrollwork } from './Page';

type Way = 'email' | 'desk';

const OVER: Record<NonNullable<Mine['note']>, string> = {
  'no-email': 'We couldn’t find an email for you on BuildingLink. You can get a code at the front desk instead.',
  declined: 'We couldn’t confirm your last request.',
  ended: 'Your membership has ended.',
};

const ASK: Record<Way, { title: string; lead: string }> = {
  email: { title: 'Confirm by email', lead: 'We’ll look you up on BuildingLink and email the address you share there. Who should we look for?' },
  desk: { title: 'Get a code at the front desk', lead: 'We’ll leave an envelope for you at the front desk. Who should we address it to?' },
};

/** One question, answered in the person's own words. */
function Who({ way, onBack, onSent }: { way: Way; onBack: () => void; onSent: () => void }) {
  const [wrote, setWrote] = useState('');
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);

  async function ask(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (!wrote.trim() || busy) return;
    setBusy(true);
    const problem = await send('/api/membership/ask', { way, wrote });
    if (problem === null) return onSent();
    setFailed(true);
    setBusy(false);
  }

  return (
    <>
      <h1>{ASK[way].title}</h1>
      <p>{ASK[way].lead}</p>
      <form className="ask" onSubmit={(event) => void ask(event)}>
        <label className="es-options__writein">
          <input
            type="text" autoFocus maxLength={120} autoComplete="off" placeholder="Your name and unit number" aria-label="Your name and unit number"
            value={wrote} onChange={(event) => { setWrote(event.target.value); setFailed(false); }}
          />
          <Button type="submit" className="ask-send" icon={<IconArrowRight />} label="Send request" disabled={busy || !wrote.trim()} />
        </label>
        {failed ? <p className="box-failed" role="alert">Your request didn’t go through. Try again in a moment.</p> : null}
      </form>
      <p className="join-aside"><Button variant="link" onClick={onBack}>Back</Button></p>
    </>
  );
}

/** The code from the email or the envelope. */
function Code({ mine, onIn, onStartOver }: { mine: Mine; onIn: () => void; onStartOver: () => void }) {
  const [code, setCode] = useState('');
  const [problem, setProblem] = useState('');
  const [busy, setBusy] = useState(false);

  async function enter(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (!code.trim() || busy) return;
    setBusy(true);
    const status = await send('/api/membership/code', { code });
    if (status === null) return onIn();
    setProblem(status === 400 ? 'That code didn’t match. Check it and try again.'
      : status === 410 ? 'That code can’t be used anymore. Start over to get a new one.'
        : 'Something went wrong. Try again in a moment.');
    setBusy(false);
  }

  return (
    <>
      <h1>Enter your code</h1>
      <p>{mine.way === 'desk' ? 'We left an envelope for you at the front desk. The code is inside.' : 'We sent a code to the email address you share on BuildingLink.'}</p>
      <form className="join-code" onSubmit={(event) => void enter(event)}>
        <input
          className="field-input field-input--code" type="text" autoFocus autoComplete="one-time-code" autoCapitalize="characters" spellCheck={false} maxLength={12}
          aria-label="Code" value={code} onChange={(event) => { setCode(event.target.value); setProblem(''); }}
        />
        <Button type="submit" size="lg" disabled={busy || !code.trim()}>Continue</Button>
        {problem ? <p className="box-failed" role="alert">{problem}</p> : null}
      </form>
      <p className="join-aside">
        {mine.expiresOn ? `The code expires ${longDay(mine.expiresOn)}. ` : null}
        <Button variant="link" onClick={onStartOver}>Start over</Button>
      </p>
    </>
  );
}

/**
 * `feature` is the page's name as a sentence starts with it: "Messages are",
 * "The directory is".
 */
export function Join({ mine, feature, email }: { mine: Mine; feature: string; email: string }) {
  const router = useRouter();
  const [way, setWay] = useState<Way | null>(null);

  // The page is drawn again from what the server now says.
  const again = (): void => {
    setWay(null);
    router.refresh();
  };
  const startOver = async (): Promise<void> => {
    if ((await send('/api/membership/start-over')) === null) again();
  };

  let step;
  if (mine.state === 'code') {
    step = <Code mine={mine} onIn={again} onStartOver={() => void startOver()} />;
  } else if (mine.state === 'asking') {
    step = (
      <>
        <h1>Your request is in</h1>
        <p>
          {mine.way === 'desk'
            ? `You asked for a code at the front desk. We’ll email ${email || 'you'} when your envelope is there.`
            : 'You asked to confirm by email. Watch the email you share on BuildingLink for next steps.'}
        </p>
        <p className="join-aside"><Button variant="link" onClick={() => void startOver()}>Start over</Button></p>
      </>
    );
  } else if (way) {
    step = <Who way={way} onBack={() => setWay(null)} onSent={again} />;
  } else {
    step = (
      <>
        <h1>Become a member</h1>
        <p>{feature} for people who live or own at Escala. How would you like to confirm that?</p>
        {mine.note ? <p className="join-over" role="status">{OVER[mine.note]}</p> : null}
        <div className="choices">
          <button type="button" className="choice" onClick={() => setWay('email')}>
            <span><b>Confirm by email</b><small>We’ll use the email you share on BuildingLink.</small></span><IconChevronRight />
          </button>
          <button type="button" className="choice" onClick={() => setWay('desk')}>
            <span><b>Get a code at the front desk</b><small>We’ll leave an envelope for you.</small></span><IconChevronRight />
          </button>
        </div>
      </>
    );
  }

  return (
    <main className="welcome join">
      <Scrollwork at="top" />
      <div className="welcome-text">{step}</div>
      <Scrollwork at="bottom" />
    </main>
  );
}
