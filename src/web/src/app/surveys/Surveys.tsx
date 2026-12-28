'use client';

// The surveys there are: the ones open now, and the ones that have closed.

import Link from 'next/link';
import { type ReactNode, useEffect, useState } from 'react';
import { surveyHref } from '../../admin';
import { type Listed, listSurveys } from '../../api';
import { dayOf } from '../../site/results';

/** One group of surveys: rows on rules, no frame. */
function Group({ title, surveys, children }: { title: string; surveys: Listed[]; children: (survey: Listed) => { detail: string; action: ReactNode } }) {
  if (surveys.length === 0) return null;
  const id = `surveys-${title.toLowerCase().replace(/\W+/g, '-')}`;
  return (
    <section className="surveys" aria-labelledby={id}>
      <h2 className="es-eyebrow" id={id}>{title}</h2>
      <ul>
        {surveys.map((survey) => {
          const { detail, action } = children(survey);
          return (
            <li key={survey.slug}>
              <div>
                <p className="surveys-title">{survey.title}</p>
                {detail ? <p className="es-value--small">{detail}</p> : null}
              </div>
              {action}
            </li>
          );
        })}
      </ul>
    </section>
  );
}

const closed = (at?: string): string => (at ? `Closed ${dayOf(at)}.` : 'Closed.');

/** `results` says whether this account may see a survey's results. */
export function SurveyList({ surveys: arrived, results }: { surveys: Listed[]; results: boolean }) {
  // The page arrives with the surveys. The browser asks once more for itself:
  // that is how a browser new to an account that has taken a survey comes to
  // remember it.
  const [surveys, setSurveys] = useState(arrived);
  useEffect(() => {
    void listSurveys().then((now) => {
      if (now) setSurveys(now);
    });
  }, []);

  return (
    <main className="listing">
      <h1 className="sv-display">Surveys</h1>
      <p className="results-back"><Link href="/" prefetch={false}>The suggestion box</Link></p>
      {surveys.length === 0 ? <p className="sv-prose">There are no surveys right now.</p> : null}
      <Group title="Open now" surveys={surveys.filter((s) => s.state === 'open')}>
        {(survey) => (survey.taken
          ? { detail: 'You’ve taken this one.', action: null }
          : { detail: survey.length, action: <Link href={`/surveys/${survey.slug}`} prefetch={false}>Take the survey</Link> })}
      </Group>
      <Group title="Past surveys" surveys={surveys.filter((s) => s.state === 'closed')}>
        {(survey) => ({
          detail: closed(survey.closedAt),
          action: results ? <Link href={surveyHref(survey.slug)} prefetch={false}>See the results</Link> : null,
        })}
      </Group>
      <Group title="Drafts" surveys={surveys.filter((s) => s.state === 'draft')}>
        {(survey) => ({ detail: survey.length, action: <Link href={`/surveys/${survey.slug}`} prefetch={false}>Look at it</Link> })}
      </Group>
    </main>
  );
}
