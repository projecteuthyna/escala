// What the pages ask the server, and what it answers.

export interface Me {
  name: string;
  email: string;
  /** Whether this account may see the survey's results. */
  results: boolean;
}

export async function whoIsHere(): Promise<Me | null> {
  try {
    const response = await fetch('/api/me', { headers: { accept: 'application/json' } });
    return response.ok ? ((await response.json()) as Me) : null;
  } catch {
    return null;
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
