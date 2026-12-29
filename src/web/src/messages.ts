// Messages: what the server answers, what the pages ask of it, and how a
// conversation is laid out to be read.

export interface Person { id: string; name: string }

/** A conversation in the list. */
export interface Listed {
  id: string; kind: 'room' | 'direct'; name: string; purpose: string; open: boolean; people: number; with?: Person;
  lastText?: string; lastBy?: string; lastMine: boolean; lastAt: string; unread: number;
}

/** A room this person has been asked into. */
export interface Invited { id: string; name: string; purpose: string; people: number; invitedBy: string }

export interface Listing { me: Person; conversations: Listed[]; invitations: Invited[] }
export interface Member { id: string; name: string; role: 'owner' | 'member' }

/** Something said, or a notice that someone joined. */
export interface Said { id: number; kind: 'said' | 'joined'; by: string; byName: string; mine: boolean; text: string; at: string; invitedBy?: string }

export interface Conversation {
  id: string; kind: 'room' | 'direct'; name: string; purpose: string; open: boolean; role: 'owner' | 'member'; with?: Person;
  people: Member[]; messages: Said[]; readTo: number; more: boolean;
  /** The other person in a direct conversation isn't in Messages now, so it can be read and not written in. */
  away: boolean;
}

export interface FoundRoom { id: string; name: string; purpose: string; people: number }
/** Someone a search turned up. The unit is empty where they have not said. */
export interface FoundPerson extends Person { unit: string }
export interface Found { people: FoundPerson[]; rooms: FoundRoom[] }
/** What one neighbor sees of another. What they have not said is empty. */
export interface Card { id: string; name: string; unit: string; email: string; phone: string; about: string; blocked: boolean; rooms: FoundRoom[] }

/** A room's own page. `role` is empty for someone not in it, who isn't told who is, and `standing` is for a room the site keeps. */
export interface RoomPage {
  id: string; name: string; purpose: string; open: boolean; count: number; role: 'owner' | 'member' | ''; invitedBy?: string; people: Member[]; standing: boolean;
}
/** A room the site keeps, and whether whoever is asking is in it. */
export interface StandingRoom { id: string; name: string; purpose: string; in: boolean }
export const peopleCount = (n: number): string => (n === 1 ? '1 person' : `${n} people`);

/** Sends something and reads what comes back, or null when it didn't go in. */
export async function ask<T>(path: string, body: unknown): Promise<T | null> {
  try {
    const response = await fetch(path, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) });
    return response.ok ? ((await response.json()) as T) : null;
  } catch {
    return null;
  }
}

/** What a conversation is called in the list and at its head. */
export const titleOf = (c: { kind: string; name: string; with?: Person }): string => (c.kind === 'direct' ? c.with?.name ?? 'A neighbor' : c.name);

/** The letters that stand for a person where there is no picture. */
export function initials(name: string): string {
  const words = name.trim().split(/\s+/).filter((w) => /\p{L}|\p{N}/u.test(w));
  const first = (w?: string): string => [...(w ?? '')].find((ch) => /\p{L}|\p{N}/u.test(ch))?.toUpperCase() ?? '';
  return words.length > 1 ? first(words[0]) + first(words[words.length - 1]) : first(words[0]) || '?';
}

/** One of four hues, always the same for the same person or room. */
export function hueOf(id: string): 'a' | 'b' | 'c' | 'd' {
  let sum = 0;
  for (const ch of id) sum = (sum * 31 + ch.charCodeAt(0)) % 9973;
  return (['a', 'b', 'c', 'd'] as const)[sum % 4] ?? 'a';
}

const sameDay = (a: Date, b: Date): boolean => a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
const daysBefore = (now: Date, days: number): Date => new Date(now.getFullYear(), now.getMonth(), now.getDate() - days);

/** The time of day. */
export const clock = (at: string): string => new Date(at).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });

/** When a conversation was last spoken in, as short as it can be said. */
export function listWhen(at: string, now = new Date()): string {
  const then = new Date(at);
  if (sameDay(then, now)) return clock(at);
  if (then > daysBefore(now, 6)) return then.toLocaleDateString([], { weekday: 'short' });
  return then.toLocaleDateString([], { month: 'short', day: 'numeric' });
}

/** The day something was said, as the mark above that day's messages. */
export function dayLabel(at: string, now = new Date()): string {
  const then = new Date(at);
  if (sameDay(then, now)) return 'Today';
  if (sameDay(then, daysBefore(now, 1))) return 'Yesterday';
  return then.toLocaleDateString([], { weekday: 'long', month: 'long', day: 'numeric' });
}

/** Who joined, in one line. */
export function joinedText(names: string[], invitedBy?: string): string {
  const who = names.length === 1 ? names[0] : names.length === 2 ? `${names[0]} and ${names[1]}` : `${names[0]} and ${names.length - 1} others`;
  return `${who} joined${invitedBy && names.length === 1 ? `, invited by ${invitedBy}` : ''}`;
}

export type Laid =
  | { kind: 'day'; key: string; label: string }
  | { kind: 'new'; key: string }
  | { kind: 'joined'; key: string; text: string }
  | { kind: 'group'; key: string; by: string; byName: string; mine: boolean; at: string; said: Said[] };

/** How long someone may pause and still be saying the same thing. */
const PAUSE = 5 * 60 * 1000;

/**
 * A conversation as it is read: a mark at each new day, one mark where what
 * is new begins, the people who joined one after another told in one line,
 * and what one person said in a run gathered under their name.
 */
export function layOut(messages: Said[], newAfter: number | null, now = new Date()): Laid[] {
  const laid: Laid[] = [];
  let day = '';
  let marked = false;
  let joining: string[] = [];
  for (const m of messages) {
    const label = dayLabel(m.at, now);
    let broke = false;
    if (label !== day) {
      day = label;
      laid.push({ kind: 'day', key: `d${m.id}`, label });
      broke = true;
    }
    if (!marked && newAfter !== null && m.id > newAfter && m.kind === 'said' && !m.mine) {
      marked = true;
      laid.push({ kind: 'new', key: 'new' });
      broke = true;
    }
    const last = laid[laid.length - 1];
    if (m.kind === 'joined') {
      if (!broke && last?.kind === 'joined' && joining.length > 0 && !m.invitedBy) {
        joining.push(m.byName);
        last.text = joinedText(joining);
      } else {
        joining = m.invitedBy ? [] : [m.byName];
        laid.push({ kind: 'joined', key: `j${m.id}`, text: joinedText([m.byName], m.invitedBy) });
      }
      continue;
    }
    joining = [];
    if (!broke && last?.kind === 'group' && last.by === m.by && Date.parse(m.at) - Date.parse(last.at) < PAUSE) {
      last.said.push(m);
      last.at = m.at;
    } else {
      laid.push({ kind: 'group', key: `g${m.id}`, by: m.by, byName: m.byName, mine: m.mine, at: m.at, said: [m] });
    }
  }
  return laid;
}
