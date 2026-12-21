// The survey: a cover, four questions a screen at a time, and a thank-you.
// No question is required. The answers are sent once, at Finish.

import { type ReactNode, useEffect, useRef, useState } from 'react';
import { send } from './api';
import { Button, Composer, Options } from '../design/components/index.js';
import { NONE, OTHER, USES, WRITTEN, labelOf } from './questions';
import { Page, Scrollwork, show, useMe } from './site/Page';

const QUESTIONS = ['wants', 'uses', 'most', 'else'];

interface Answers {
  wants: string;
  /** What is picked on the list: any of the uses, or "none of these" alone. */
  picks: string[];
  other: string;
  mattersMost: string;
  inTheWay: string;
  anythingElse: string;
}

const uses = (a: Answers): string[] => a.picks.filter((key) => key !== NONE);

/** What "Which one matters most?" can offer: what was chosen, and what was written. */
function mostOptions(a: Answers): Array<{ value: string; label: string }> {
  const options = uses(a).map((key) => ({ value: key, label: labelOf(key) }));
  if (a.other.trim()) options.push({ value: OTHER, label: a.other.trim() });
  if (options.length > 0 && a.wants.trim()) options.push({ value: WRITTEN, label: labelOf(WRITTEN) });
  return options;
}

/** The steps this person will see: the third question is skipped when there is nothing to choose between. */
const steps = (a: Answers): string[] => ['intro', 'wants', 'uses', ...(mostOptions(a).length > 0 ? ['most'] : []), 'else', 'close'];

function Cover({ title, children, actions }: { title: string; children: ReactNode; actions: ReactNode }) {
  return (
    <section className="sv-cover">
      <Scrollwork at="top" />
      <h1 tabIndex={-1}>{title}</h1>
      <div className="sv-cover-text">{children}</div>
      <div className="sv-cover-actions">{actions}</div>
      <Scrollwork at="bottom" />
    </section>
  );
}

function Survey() {
  const me = useMe();
  const [step, setStep] = useState('intro');
  const [answers, setAnswers] = useState<Answers>({ wants: '', picks: [], other: '', mattersMost: '', inTheWay: '', anythingElse: '' });
  const [problem, setProblem] = useState('');
  const [sending, setSending] = useState(false);
  const main = useRef<HTMLElement>(null);
  const set = (change: Partial<Answers>): void => setAnswers((before) => ({ ...before, ...change }));

  // A new step starts at the top, and its heading takes the focus, so a screen reader starts there.
  const first = useRef(true);
  useEffect(() => {
    if (first.current) {
      first.current = false;
      return;
    }
    window.scrollTo(0, 0);
    main.current?.querySelector<HTMLElement>('h1')?.focus({ preventScroll: true });
  }, [step]);

  const offered = mostOptions(answers);
  const mattersMost = offered.some((option) => option.value === answers.mattersMost) ? answers.mattersMost : '';

  async function finish(): Promise<boolean> {
    setProblem('');
    const none = answers.picks.includes(NONE);
    const status = await send('/api/survey', {
      wants: answers.wants,
      uses: none ? [NONE] : uses(answers),
      usesOther: none ? '' : answers.other.trim(),
      mattersMost,
      inTheWay: mattersMost ? answers.inTheWay : '',
      anythingElse: answers.anythingElse,
    });
    if (status === null) return true;
    setProblem(status === 429 ? 'We’ve had a lot of surveys from here today. Try again tomorrow.' : 'Your answers didn’t go through. Try again in a moment.');
    return false;
  }

  async function go(by: 1 | -1): Promise<void> {
    const order = steps(answers);
    const next = order[order.indexOf(step) + by];
    if (!next) return;
    if (next === 'close') {
      setSending(true);
      const sent = await finish();
      setSending(false);
      if (!sent) return;
    }
    setStep(next);
  }

  // A question keeps its number whatever was answered before it.
  const number = QUESTIONS.indexOf(step) + 1;
  const question = (title: ReactNode, hint: string | null, body: ReactNode, next = 'Next'): ReactNode => (
    <section className="sv-step">
      <p className="es-eyebrow">Question {number} of {QUESTIONS.length}</p>
      <h1 className="sv-q" tabIndex={-1}>{title}</h1>
      {hint ? <p className="sv-hint">{hint}</p> : null}
      {body}
      {problem ? <p className="sv-error" role="alert">{problem}</p> : null}
      <div className="sv-nav">
        <Button variant="quiet" onClick={() => void go(-1)}>Back</Button>
        <Button disabled={sending} onClick={() => void go(1)}>{next}</Button>
      </div>
    </section>
  );

  let screen: ReactNode;
  if (step === 'intro') {
    screen = (
      <Cover title="An app for Escala residents?" actions={<Button size="lg" onClick={() => void go(1)}>Start the survey</Button>}>
        <p>I’m Frank Byrum, and I live at Escala. BuildingLink works well for some things, but I sometimes struggle with it, and I wish it did more and were simpler to use. I’m thinking about building an app for the people who live here that fills those gaps.</p>
        <p>Before I decide, I’d like to know whether you’d want one and what it should do.</p>
        <p>This is my own idea, not the Association’s. BuildingLink remains the Association’s app. This would be something separate.</p>
        <p>The survey takes about three minutes, and your answers are anonymous.</p>
      </Cover>
    );
  } else if (step === 'wants') {
    screen = question(
      <label htmlFor="wants">What would you want an app for Escala residents to do?</label>, 'Anything at all. One idea is plenty.',
      <Composer send={false} className="sv-answer" id="wants" maxLength={4000} defaultValue={answers.wants} onChange={(wants) => set({ wants })} />,
    );
  } else if (step === 'uses') {
    screen = question(
      'Which of these would you use in a separate app, outside BuildingLink?', 'Choose any.',
      <Options
        multiple className="sv-answer" label="Which of these would you use?"
        options={USES.map(([value, label]) => ({ value, label }))}
        none={{ value: NONE, label: labelOf(NONE) }}
        defaultValue={answers.picks} onChange={(picks) => set({ picks: picks as string[] })}
        writeIn={{ placeholder: 'Something else? Write it here.', label: labelOf(OTHER), defaultValue: answers.other, onChange: (other) => set({ other }) }}
      />,
    );
  } else if (step === 'most') {
    screen = question(
      'Which one matters most to you?', null,
      <>
        <Options
          className="sv-answer" label="Which one matters most to you?" options={offered}
          defaultValue={mattersMost} onChange={(value) => set({ mattersMost: value as string })}
        />
        <h2 className="sv-q sv-q--second"><label htmlFor="in-the-way">What gets in the way of that today?</label></h2>
        <Composer send={false} className="sv-answer" id="in-the-way" maxLength={4000} note="Optional." defaultValue={answers.inTheWay} onChange={(inTheWay) => set({ inTheWay })} />
      </>,
    );
  } else if (step === 'else') {
    screen = question(
      <label htmlFor="anything-else">Is there anything else about how you get information or get things done in the building today that you’d change?</label>, null,
      <Composer send={false} className="sv-answer" id="anything-else" maxLength={4000} note="Optional." defaultValue={answers.anythingElse} onChange={(anythingElse) => set({ anythingElse })} />,
      'Finish',
    );
  } else {
    // Someone already signed in isn't asked to create an account.
    screen = (
      <Cover
        title="Thank you."
        actions={me ? <Button size="lg" href="/">Done</Button> : (
          <>
            <Button size="lg" href="/signin">Create an account to stay involved</Button>
            <Button variant="quiet" href="/">No, thanks</Button>
          </>
        )}
      >
        <p>I appreciate the time and thought you’ve given this. Every answer helps me decide whether to build an app for Escala residents, and what it should do.</p>
        {me ? null : <p>Create an account to stay involved. I’ll keep you updated as this takes shape and ask for your view again along the way. We’ll email you a one-time code; there’s no password to remember.</p>}
        <p>Your survey answers stay anonymous.</p>
      </Cover>
    );
  }

  return (
    <Page plain>
      {number > 0 ? <div className="sv-bar" aria-hidden="true"><span style={{ width: `${Math.round((number / QUESTIONS.length) * 100)}%` }} /></div> : null}
      <main className="sv-main" ref={main} key={step}>{screen}</main>
    </Page>
  );
}

show(<Survey />);
