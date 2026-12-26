// Membership as the pages hold it: where someone's request stands, what a
// member keeps about themselves, and what whoever keeps the membership works from.

/** Where someone's membership stands, as they see it. */
export interface Mine {
  state: 'none' | 'asking' | 'code' | 'member';
  /** How they asked: by email, or for a code at the front desk. */
  way?: 'email' | 'desk';
  /** Why their last request or membership is over, when it is. */
  note?: 'no-email' | 'declined' | 'ended';
  /** The last day their code can be entered. */
  expiresOn?: string;
  /** Whether a member has been shown their choices once. */
  welcomed: boolean;
}

/** What a member keeps about themselves. */
export interface Profile { id: string; name: string; listed: boolean; unit: string; email: string; phone: string; about: string; signedInWith: string }

/** A member as the directory lists them. */
export interface Entry { id: string; name: string; unit: string; email: string; phone: string; about: string; mine: boolean }

export interface Asking { id: string; name: string; email: string; way: 'email' | 'desk'; wrote: string; askedAt: string }
export interface Waiting extends Omit<Asking, 'askedAt'> { code: string; codeTo: string; expiresOn: string; readyAt?: string }
/** `invitation` is the invitation code they came in by, when they did. */
export interface Joined { id: string; name: string; email: string; memberAt: string; listed: boolean; unit: string; invitation: string }
export interface Closed { id: string; name: string; email: string; note: 'no-email' | 'declined' | 'ended'; closedAt: string }
export interface Change { id: number; account: string; name: string; what: 'name' | 'unit'; was: string; became: string; at: string }
/** An invitation code and who has used it. `over` says why it can no longer be used, when it can't. A name is empty once the account is gone. */
export interface Invitation { code: string; note: string; max: number; madeAt: string; expiresOn: string; over: '' | 'full' | 'expired' | 'canceled'; used: Array<{ name: string; at: string }> }
export interface Kept { asking: Asking[]; waiting: Waiting[]; members: Joined[]; closed: Closed[]; changes: Change[]; invitations: Invitation[] }

/** A code as it is read off paper: in fours. */
export const spaced = (code: string): string => code.replace(/(.{4})(?=.)/g, '$1 ');

/** Where an invitation code's link leads: whoever follows it and signs in has entered the code. */
export const joinPath = (code: string): string => `/join/${encodeURIComponent(code)}`;

/** What to say when an invitation code didn't let someone in, by the status the server answered. */
export const refused = (status: number): string =>
  status === 400 ? 'That code didn’t match. Check it and try again.'
    : status === 403 ? 'This account can’t use an invitation code.'
      : status === 410 ? 'That code can’t be used anymore.'
        : status === 429 ? 'That’s too many tries. Try again later.'
          : 'Something went wrong. Try again in a moment.';

/** A day, written out: January 22. */
export const longDay = (date: string): string =>
  new Date(`${date}T12:00:00Z`).toLocaleDateString('en-US', { month: 'long', day: 'numeric', timeZone: 'UTC' });
