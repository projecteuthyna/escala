// What the pages ask the server from the browser, and what it answers.

import type { Answers, Definition, Option, State } from './surveys';

export interface Me {
  id?: string;
  name: string;
  email: string;
  /** Whether this account may open the admin pages. */
  admin: boolean;
  /** Whether this account is in Messages: a member who has turned it on. */
  messages: boolean;
  /** Whether this account is a member. */
  member: boolean;
}

/** One of our own governance pages, as it is kept. */
export interface RolePage { slug: string; markdown: string }

/** An Association document, as it is kept. */
export interface OfficialPage { slug: string; html: string }

/** A survey in the home page's list. */
export interface Listed { slug: string; title: string; length: string; state: State; closedAt?: string; taken: boolean }

/** A survey as its own page needs it. */
export interface Asked { slug: string; state: State; definition: Definition; taken: boolean }

export interface Tally { key: string; count: number }
export interface KeptAnswers { id: string; receivedOn: string; answers: Answers }
/** A note, and the address of the page it was written on. */
export interface Note { id: string; receivedOn: string; note: string; page: string }
export interface Source { source: string; firstAt: string; lastAt: string; surveys: number; notes: number; refused: number; blocked: boolean }

/** One survey's results. */
export interface SurveyResults {
  slug: string; state: State; definition: Definition; responses: number; accounts: number;
  tallies: Array<{ question: string; counts: Tally[] }>; answers: KeptAnswers[];
}

/** Everything that isn't one survey's own. */
export interface Overview {
  surveys: Array<{ slug: string; title: string; state: State; responses: number }>;
  notes: Note[]; sources: Source[];
}

/** The home page's question. The counts are there once this person has answered and `shownAt` answers are in. */
export interface HomeQuestion { slug: string; ask: string; options: Option[]; taken: boolean; shownAt: number; counts?: Tally[] }

/** What the home page says is good to know: a line, and a sentence or two under it. */
export interface GoodToKnow { title: string; body: string }

/** What the page of an app that isn’t open yet says, and what its box asks. */
export interface ComingSoon { title: string; paragraphs: string[]; ask: string }

/** Who is here: the account, null for someone not signed in, or undefined when the server couldn't be asked. */
export async function whoIsHere(): Promise<Me | null | undefined> {
  try {
    const response = await fetch('/api/me', { headers: { accept: 'application/json' } });
    if (response.ok) return (await response.json()) as Me;
    return response.status === 401 ? null : undefined;
  } catch {
    return undefined;
  }
}

/** The surveys there are, or null when the server couldn't be asked. */
export async function listSurveys(): Promise<Listed[] | null> {
  return read<Listed[]>('/api/surveys');
}

/** Reads something from the server, or null when it can't be read. */
export async function read<T>(path: string): Promise<T | null> {
  try {
    const response = await fetch(path, { headers: { accept: 'application/json' } });
    return response.ok ? ((await response.json()) as T) : null;
  } catch {
    return null;
  }
}

/** Sends something to the server. Answers null when it went in, or the response's status, or 0 when nothing came back. */
export async function send(path: string, body?: unknown): Promise<number | null> {
  try {
    const response = await fetch(path, {
      method: 'POST',
      ...(body === undefined ? {} : { headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) }),
    });
    return response.ok ? null : response.status;
  } catch {
    return 0;
  }
}
