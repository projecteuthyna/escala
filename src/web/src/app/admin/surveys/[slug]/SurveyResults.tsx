'use client';

// One survey's results: for each
// question the counts or what was written, then every response.

import Link from 'next/link';
import { useCallback, useState } from 'react';
import { SURVEYS } from '../../../../admin';
import { type SurveyResults, type Tally, read, send } from '../../../../api';
import { Act, Line, Said, count, day } from '../../../../site/results';
import { type Definition, NONE, OTHER, type Question, WRITTEN, inWords, labelOf, questionsOf } from '../../../../surveys';

/** Every key a question could be answered with, in the order it offers them, whether or not anyone picked it. */
function everyKey(survey: Definition, question: Question): string[] {
  const source = question.from ? questionsOf(survey).find((q) => q.id === question.from) : question;
  return [
    ...(source?.options ?? []).map((o) => o.id),
    ...(source?.writeIn ? [OTHER] : []),
    ...(question.written ? [WRITTEN] : []),
    ...(!question.from && source?.none ? [NONE] : []),
  ];
}

function TallyList({ survey, question, tallies, of }: { survey: Definition; question: Question; tallies: Tally[]; of: number }) {
  const counts = new Map(tallies.map((t) => [t.key, t.count]));
  const keys = [...new Set([...tallies.map((t) => t.key), ...everyKey(survey, question)])];
  return (
    <ol className="tally">
      {keys.map((key) => {
        const n = counts.get(key) ?? 0;
        return (
          <li key={key}>
            <span className="tally-label">{labelOf(survey, question, key)}</span>
            <span className="es-value tally-count">{n}</span>
            <span className="tally-bar" style={{ width: `${of > 0 ? Math.round((n / of) * 100) : 0}%` }} />
          </li>
        );
      })}
    </ol>
  );
}

const STATES = { draft: 'It is a draft', open: 'It is open', closed: 'It has closed' };

/** The results as the page arrived with them, read again after each change. */
export function SurveyResultsView({ slug, arrived }: { slug: string; arrived: SurveyResults | null }) {
  const [results, setResults] = useState<SurveyResults | null>(arrived);
  const reread = useCallback(async (): Promise<void> => setResults(await read<SurveyResults>(`/api/results/surveys/${slug}`)), [slug]);

  async function remove(id: string): Promise<void> {
    if (!window.confirm('Remove this response for good?')) return;
    if ((await send(`/api/results/answers/${id}/remove`)) === null) await reread();
  }

  const r = results;
  if (r === null) {
    return (
      <main className="results adm-in">
        <h2 className="sv-display">Survey results</h2>
        <p className="sv-prose">The results can’t be read right now.</p>
      </main>
    );
  }
  const survey = r.definition;
  const questions = questionsOf(survey);
  return (
    <main className="results adm-in">
      <p className="results-back"><Link href={SURVEYS} prefetch={false}>All surveys</Link></p>
      <h2 className="sv-display">{survey.title}</h2>
      <p className="sv-prose">
        {`${count(r.responses, 'response', 'responses')}, and ${count(r.accounts, 'account', 'accounts')} whose owner has taken it. ${STATES[r.state]}.`}
      </p>
      {questions.map((question) => (
        <section key={question.id}>
          <h3 className="results-q">{question.ask}</h3>
          {question.kind === 'written' ? (
            <Said>
              {r.answers.filter((a) => inWords(survey, question, a.answers))
                .map((a) => <li key={a.id}><p className="said-line">{inWords(survey, question, a.answers)}</p></li>)}
            </Said>
          ) : (
            <TallyList survey={survey} question={question} tallies={r.tallies.find((t) => t.question === question.id)?.counts ?? []} of={r.responses} />
          )}
        </section>
      ))}
      <section>
        <h3 className="es-eyebrow">Every response</h3>
        <Said>
          {r.answers.map((a) => (
            <li key={a.id}>
              <p className="es-value--small">{day(a.receivedOn)}</p>
              {questions.map((question, index) => <Line key={question.id} label={`${index + 1}.`} text={inWords(survey, question, a.answers)} />)}
              <Act variant="quiet" act={() => remove(a.id)}>Remove</Act>
            </li>
          ))}
        </Said>
      </section>
    </main>
  );
}
