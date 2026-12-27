'use client';

// A survey, asked from its definition: a cover, its questions a screen at a
// time, and a thank-you. No question is required. The answers are sent once,
// at Finish.

import { type ReactNode, useEffect, useRef, useState } from 'react';
import { send } from '../../../api';
import { Button, Composer, Options } from '../../../../design/components/index.js';
import { Scrollwork } from '../../../site/Page';
import { type Answers, type Definition, NONE, type Picks, type Question, type State, blank, offered, stepsShown, toSend } from '../../../surveys';

function Cover({ title, hello, children, actions }: { title: string; hello?: string | null; children: ReactNode; actions: ReactNode }) {
  return (
    <section className="sv-cover">
      <Scrollwork at="top" />
      {hello ? <p className="sv-hello">{hello}</p> : null}
      <h1 tabIndex={-1}>{title}</h1>
      <div className="sv-cover-text">{children}</div>
      <div className="sv-cover-actions">{actions}</div>
      <Scrollwork at="bottom" />
    </section>
  );
}

const paragraphs = (lines: string[]): ReactNode => lines.map((line) => <p key={line}>{line}</p>);

/** `name` is the first name of whoever is signed in, where they have one. */
export function Survey({ slug, state, survey, signedIn, name = null }: { slug: string; state: State; survey: Definition; signedIn: boolean; name?: string | null }) {
  const [at, setAt] = useState<'cover' | 'thanks' | number>('cover');
  const [answers, setAnswers] = useState<Answers>(() => blank(survey));
  const [problem, setProblem] = useState('');
  const [sending, setSending] = useState(false);
  const main = useRef<HTMLElement>(null);
  const set = (id: string, answer: string | Partial<Picks>): void => setAnswers((before) => ({
    ...before,
    [id]: typeof answer === 'string' ? answer : { ...(before[id] as Picks), ...answer },
  }));

  // A new screen starts at the top, and its heading takes the focus, so a screen reader starts there.
  const first = useRef(true);
  useEffect(() => {
    if (first.current) {
      first.current = false;
      return;
    }
    window.scrollTo(0, 0);
    main.current?.querySelector<HTMLElement>('h1')?.focus({ preventScroll: true });
  }, [at]);

  async function finish(): Promise<boolean> {
    setProblem('');
    const status = await send(`/api/surveys/${slug}/answers`, toSend(survey, answers));
    if (status === null) return true;
    setProblem(
      status === 429 ? 'We’ve had a lot of surveys from here today. Try again tomorrow.'
        : status === 409 ? 'This survey isn’t open, so your answers weren’t sent.'
          : 'Your answers didn’t go through. Try again in a moment.',
    );
    return false;
  }

  async function go(by: 1 | -1): Promise<void> {
    const shown = stepsShown(survey, answers);
    const order: Array<'cover' | 'thanks' | number> = ['cover', ...shown, 'thanks'];
    const next = order[order.indexOf(at) + by];
    if (next === undefined) return;
    if (next === 'thanks') {
      setSending(true);
      const sent = await finish();
      setSending(false);
      if (!sent) return;
    }
    setAt(next);
  }

  function answer(question: Question): ReactNode {
    if (question.kind === 'written') {
      return (
        <Composer
          send={false} className="sv-answer" id={question.id} maxLength={4000} note={question.note}
          defaultValue={answers[question.id] as string} onChange={(text) => set(question.id, text)}
        />
      );
    }
    if (question.kind === 'choose-any') {
      const chosen = answers[question.id] as Picks;
      return (
        <Options
          multiple className="sv-answer" label={question.ask}
          options={(question.options ?? []).map((o) => ({ value: o.id, label: o.label }))}
          none={question.none ? { value: NONE, label: question.none } : undefined}
          defaultValue={chosen.picked} onChange={(picked) => set(question.id, { picked: picked as string[] })}
          writeIn={question.writeIn ? {
            placeholder: question.writeIn.placeholder, label: question.writeIn.label,
            defaultValue: chosen.other, onChange: (other) => set(question.id, { other }),
          } : undefined}
        />
      );
    }
    const options = offered(survey, question, answers);
    const picked = answers[question.id] as string;
    return (
      <Options
        className="sv-answer" label={question.ask} options={options}
        defaultValue={options.some((o) => o.value === picked) ? picked : ''} onChange={(value) => set(question.id, value as string)}
      />
    );
  }

  let screen: ReactNode;
  if (at === 'cover') {
    screen = (
      <Cover
        title={survey.title} hello={name ? `Hello, ${name}.` : null}
        actions={state === 'closed' ? <Button size="lg" href="/">Go to the home page</Button> : <Button size="lg" onClick={() => void go(1)}>Start the survey</Button>}
      >
        {state === 'closed' ? <p>This survey has closed.</p> : paragraphs(survey.cover)}
        {state === 'draft' ? <p className="sv-draft">This is a draft. Only the accounts that see results can open it, and it takes no answers until it is opened.</p> : null}
      </Cover>
    );
  } else if (at === 'thanks') {
    screen = (
      <Cover
        title="Thank you."
        actions={signedIn ? <Button size="lg" href="/">Done</Button> : (
          <>
            <Button size="lg" href="/signin">Create an account to stay involved</Button>
            <Button variant="quiet" href="/">No, thanks</Button>
          </>
        )}
      >
        {paragraphs(survey.thanks)}
        {signedIn ? null : <p>Create an account to stay involved. I’ll keep you updated as this takes shape and ask for your view again along the way. We’ll email you a one-time code; there’s no password to remember.</p>}
        <p>We don’t keep your name with your survey answers.</p>
      </Cover>
    );
  } else {
    const shown = stepsShown(survey, answers);
    const last = shown[shown.length - 1] === at;
    screen = (
      <section className="sv-step">
        {/* A question keeps its number whatever was answered before it. */}
        <p className="es-eyebrow">Question {at + 1} of {survey.steps.length}</p>
        {(survey.steps[at]?.questions ?? []).map((question, index) => {
          const words = question.kind === 'written' ? <label htmlFor={question.id}>{question.ask}</label> : question.ask;
          return (
            <div key={question.id}>
              {index === 0 ? <h1 className="sv-q" tabIndex={-1}>{words}</h1> : <h2 className="sv-q sv-q--second">{words}</h2>}
              {question.hint ? <p className="sv-hint">{question.hint}</p> : null}
              {answer(question)}
            </div>
          );
        })}
        {problem ? <p className="sv-error" role="alert">{problem}</p> : null}
        <div className="sv-nav">
          <Button variant="quiet" onClick={() => void go(-1)}>Back</Button>
          <Button disabled={sending} onClick={() => void go(1)}>{last ? 'Finish' : 'Next'}</Button>
        </div>
      </section>
    );
  }

  return (
    <>
      {typeof at === 'number' ? <div className="sv-bar" aria-hidden="true"><span style={{ width: `${Math.round(((at + 1) / survey.steps.length) * 100)}%` }} /></div> : null}
      <main className="sv-main" ref={main} key={at}>{screen}</main>
    </>
  );
}
