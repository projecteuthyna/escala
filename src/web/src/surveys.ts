// A survey as data: what it asks, what an answer to it looks like, and the
// rules the page and the service both keep (Surveys/Definition.cs).

export interface Option { id: string; label: string }

export interface Question {
  id: string;
  kind: 'written' | 'choose-any' | 'choose-one';
  ask: string;
  hint?: string;
  /** A quiet line at the foot of a written answer, such as "Optional." */
  note?: string;
  options?: Option[];
  /** choose-any: the words for an option that stands alone. */
  none?: string;
  /** choose-any: a line to write on, for something the list doesn't have. */
  writeIn?: { label: string; placeholder: string };
  /** choose-one: the earlier choose-any whose picks this one offers. */
  from?: string;
  /** choose-one, with `from`: also offers what was written in an earlier question. */
  written?: { question: string; label: string };
}

export interface Definition {
  title: string;
  /** How long it is, in words, for the list of surveys. */
  length: string;
  cover: string[];
  thanks: string[];
  /** What is asked, a screen at a time. */
  steps: Array<{ questions: Question[] }>;
}

export type State = 'draft' | 'open' | 'closed';

/** What was picked on a list, and what was written under it. */
export interface Picks { picked: string[]; other: string }
export type Answer = string | Picks;
export type Answers = Record<string, Answer>;

/** In an answer: the option that stands alone, what was written in, and what was written in the earlier question. */
export const NONE = 'none';
export const OTHER = 'other';
export const WRITTEN = 'written';

export const questionsOf = (survey: Definition): Question[] => survey.steps.flatMap((step) => step.questions);

const text = (answers: Answers, id: string): string => {
  const answer = answers[id];
  return typeof answer === 'string' ? answer : '';
};
const picks = (answers: Answers, id: string): Picks => {
  const answer = answers[id];
  return typeof answer === 'object' ? answer : { picked: [], other: '' };
};

/** Nothing answered yet. */
export const blank = (survey: Definition): Answers =>
  Object.fromEntries(questionsOf(survey).map((q) => [q.id, q.kind === 'choose-any' ? { picked: [], other: '' } : '']));

/** What a choose-one can offer: its own options, or what was picked and written before it. */
export function offered(survey: Definition, question: Question, answers: Answers): Array<{ value: string; label: string }> {
  if (!question.from) return (question.options ?? []).map((o) => ({ value: o.id, label: o.label }));
  const source = questionsOf(survey).find((q) => q.id === question.from);
  const chosen = picks(answers, question.from);
  const options = chosen.picked.filter((key) => key !== NONE)
    .map((key) => ({ value: key, label: source?.options?.find((o) => o.id === key)?.label ?? key }));
  if (chosen.other.trim()) options.push({ value: OTHER, label: chosen.other.trim() });
  if (options.length > 0 && question.written && text(answers, question.written.question).trim()) {
    options.push({ value: WRITTEN, label: question.written.label });
  }
  return options;
}

/** The screens this person will see, by number: one that opens on a choice with nothing to choose between is skipped. */
export function stepsShown(survey: Definition, answers: Answers): number[] {
  return survey.steps.flatMap((step, index) => {
    const first = step.questions[0];
    return first?.kind === 'choose-one' && offered(survey, first, answers).length === 0 ? [] : [index];
  });
}

/** The answers as they are sent: trimmed, with nothing from a screen that wasn't shown or a choice no longer on offer. */
export function toSend(survey: Definition, answers: Answers): Answers {
  const shown = new Set(stepsShown(survey, answers));
  return Object.fromEntries(survey.steps.flatMap((step, index) => step.questions.map((q): [string, Answer] => {
    if (q.kind === 'choose-any') {
      const chosen = shown.has(index) ? picks(answers, q.id) : { picked: [], other: '' };
      const none = chosen.picked.includes(NONE);
      return [q.id, { picked: none ? [NONE] : chosen.picked, other: none ? '' : chosen.other.trim() }];
    }
    const value = shown.has(index) ? text(answers, q.id) : '';
    if (q.kind === 'written') return [q.id, value.trim()];
    return [q.id, offered(survey, q, answers).some((o) => o.value === value) ? value : ''];
  })));
}

/** The words for something picked in answer to a question, as the results show it. */
export function labelOf(survey: Definition, question: Question, key: string): string {
  const source = question.from ? questionsOf(survey).find((q) => q.id === question.from) : question;
  if (key === NONE) return source?.none ?? key;
  if (key === OTHER) return source?.writeIn?.label ?? key;
  if (key === WRITTEN) return question.written?.label ?? key;
  return source?.options?.find((o) => o.id === key)?.label ?? key;
}

/** One answer in words, as the results show it: what was written, or what was picked. Empty when nothing was. */
export function inWords(survey: Definition, question: Question, answers: Answers): string {
  if (question.kind === 'written') return text(answers, question.id);
  if (question.kind === 'choose-any') {
    const chosen = picks(answers, question.id);
    return [
      ...chosen.picked.map((key) => labelOf(survey, question, key)),
      ...(chosen.other ? [`${question.writeIn?.label ?? 'Other'}: ${chosen.other}`] : []),
    ].join(' · ');
  }
  const one = text(answers, question.id);
  if (one === OTHER && question.from) return picks(answers, question.from).other;
  return one ? labelOf(survey, question, one) : '';
}
