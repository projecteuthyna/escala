// What a page asks the .NET service while it is being drawn on the server,
// as the person whose request it is: their cookies go along.
import 'server-only';
import { cookies } from 'next/headers';
import type { Me, Results } from '../api';

const api = process.env.ESCALA_API_URL ?? 'http://127.0.0.1:8081';

/** What the service answers, or null when it answers anything but yes, or not at all. */
async function ask<T>(path: string): Promise<T | null> {
  try {
    const response = await fetch(`${api}${path}`, {
      headers: { accept: 'application/json', cookie: (await cookies()).toString() },
      cache: 'no-store',
    });
    return response.ok ? ((await response.json()) as T) : null;
  } catch {
    return null;
  }
}

/** Who is here, or null for someone not signed in. */
export const whoIsHere = (): Promise<Me | null> => ask<Me>('/api/me');

export const surveyTaken = async (): Promise<boolean> => (await ask<{ taken: boolean }>('/api/survey'))?.taken ?? false;

export const readResults = (): Promise<Results | null> => ask<Results>('/api/results');

/** The version the service was built from, or null when it doesn't answer. */
export async function apiVersion(): Promise<string | null> {
  try {
    const response = await fetch(`${api}/healthz`, { cache: 'no-store' });
    return response.ok ? ((await response.json()) as { version: string }).version : null;
  } catch {
    return null;
  }
}
