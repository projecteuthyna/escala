// What the pages ask the server from the browser, and what it answers.

export interface Me {
  name: string;
  email: string;
  /** Whether this account may see the survey's results. */
  results: boolean;
}

export interface Tally { key: string; count: number }
export interface Answers {
  id: string; receivedOn: string; wants: string; uses: string[]; usesOther: string;
  mattersMost: string; inTheWay: string; anythingElse: string;
}
export interface Note { id: string; receivedOn: string; note: string }
export interface Source { source: string; firstAt: string; lastAt: string; surveys: number; notes: number; refused: number; blocked: boolean }
export interface Results {
  responses: number; accounts: number; uses: Tally[]; mattersMost: Tally[];
  answers: Answers[]; notes: Note[]; sources: Source[];
}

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

export async function surveyTaken(): Promise<boolean> {
  try {
    const response = await fetch('/api/survey', { headers: { accept: 'application/json' } });
    return response.ok && ((await response.json()) as { taken: boolean }).taken;
  } catch {
    return false;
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
