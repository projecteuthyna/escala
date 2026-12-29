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
}

/** What a member keeps about themselves. */
export interface Profile { id: string; name: string; unit: string; email: string; phone: string; about: string; signedInWith: string }

export interface Asking { id: string; name: string; email: string; way: 'email' | 'desk'; wrote: string; askedAt: string }
export interface Waiting extends Omit<Asking, 'askedAt'> { code: string; codeTo: string; expiresOn: string; readyAt?: string }
/** `invitation` is the invitation code they came in by, when they did. */
export interface Joined { id: string; name: string; email: string; memberAt: string; unit: string; invitation: string }
export interface Closed { id: string; name: string; email: string; note: 'no-email' | 'declined' | 'ended'; closedAt: string }
export interface Change { id: number; account: string; name: string; what: 'name' | 'unit'; was: string; became: string; at: string }
/** An invitation code and who has used it. `over` says why it can no longer be used, when it can't, and `by` which member's own link it is, when it is one. One of those has no `max` and no `expiresOn`: it lets in as many as come, until it is turned off. A name is empty once the membership or the account is gone. */
export interface Invitation { code: string; note: string; by: string; max?: number; madeAt: string; expiresOn?: string; over: '' | 'full' | 'expired' | 'canceled'; used: Array<{ name: string; at: string }> }
export interface Kept { asking: Asking[]; waiting: Waiting[]; members: Joined[]; closed: Closed[]; changes: Change[]; invitations: Invitation[] }

/** The link a member passes to neighbors: the name it can say it is from (empty when they have none to show), whether it does, and how many have joined by it. */
export interface SignUpLink { code: string; name: string; named: boolean; joined: number }

/** Whether an invitation can still be used, and the neighbor it is from when it says. */
export interface Standing { standing: 'good' | 'over' | 'none'; by?: string }

/** How people get in, as anyone is told it. */
export const BY_INVITATION = 'Inside Escala is by invitation, from one neighbor to another.';
/** What an invitation says of the site. */
export const WHY_JOIN = 'Get to know your neighbors, swap recommendations, and hear what’s going on in the building.';
export const invitedBy = (name?: string): string => `${name || 'A neighbor'} invited you to Inside Escala.`;

/** A code as it is read off paper: in fours. */
export const spaced = (code: string): string => code.replace(/(.{4})(?=.)/g, '$1 ');

/** The invitation code in what someone typed or pasted: a link, the message a link came in, or the code itself, however it was spaced. Empty when there is none. */
export function codeIn(written: string): string {
  const link = /\/join\/([^\s/?#]+)/i.exec(written);
  return (link ? link[1]! : written).replace(/[^a-z0-9]/gi, '').toUpperCase().slice(0, 32);
}

/** Where someone who becomes a member goes when they came from nowhere in particular. */
const START = '/';

/** The page to go on to: the one asked for when it is one of the site's own, and `otherwise` when it isn't. */
export const pageToGoTo = (asked: unknown, otherwise = START): string =>
  typeof asked === 'string' && asked.length <= 256 && /^\/(?![/\\])[^\\\p{Cc}]+$/u.test(asked) ? asked : otherwise;

const goingOn = (to: string): string => (to === START ? '' : `?to=${encodeURIComponent(to)}`);

/** Where an invitation code's link leads: whoever follows it and signs in has entered the code. `to` is the page they go on to. */
export const joinPath = (code: string, to = START): string => `/join/${encodeURIComponent(code)}${goingOn(to)}`;

/** Where someone without a link begins an account: the code is asked for first. */
export const createPath = (to = START): string => `/join${goingOn(to)}`;

/** Signing in, or making an account, and coming back to a page of the site's. */
export const signInPath = (to: string): string => `/signin?return=${encodeURIComponent(to)}`;
export const signUpPath = (to: string): string => `${signInPath(to)}&create=1`;

/** What to say when an invitation code didn't let someone in, by the status the server answered. */
export const refused = (status: number): string =>
  status === 400 ? 'That invitation code didn’t match. Check it and try again.'
    : status === 410 ? 'That invitation can’t be used anymore.'
        : status === 429 ? 'That’s too many tries. Try again later.'
          : 'Something went wrong. Try again in a moment.';

/** A day, written out: January 22. */
export const longDay = (date: string): string =>
  new Date(`${date}T12:00:00Z`).toLocaleDateString('en-US', { month: 'long', day: 'numeric', timeZone: 'UTC' });
