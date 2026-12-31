// The admin pages as they are held: everyone with an account or a membership,
// and how the site is doing. The account is what Entra keeps, and the
// membership what the site keeps (Admin/AdminEndpoints.cs).

/** Whether something the service asked for could be read: it could, the service isn't allowed it, or it didn't answer. */
export type Read = 'ok' | 'refused' | 'down';

/** The account someone signs in with. `agreed` is absent for one from before the checkbox at sign-up. */
export interface Account {
  id: string; name: string; email: string; signsInWith: 'email' | 'google' | 'apple' | 'euthyna' | 'microsoft' | 'other';
  createdAt?: string; lastSignInAt?: string; enabled: boolean; agreed?: boolean; admin: boolean;
}
export interface Membership {
  id: string; name: string; email: string; state: 'asking' | 'code' | 'member' | 'closed'; way: 'email' | 'desk' | 'invitation' | 'added';
  unit: string; askedAt: string; memberAt?: string; closedAt?: string; note: '' | 'no-email' | 'declined' | 'ended'; invitation: string; invitedBy: string;
  /** Whether they have Messages on, without which no neighbor can find them. */
  messages: boolean;
}
export interface Person { id: string; account?: Account; membership?: Membership }
export interface People { directory: Read; everyone: Person[] }

export interface Check { name: 'database' | 'directory' | 'documents'; state: Read; ms: number }
export interface Job { name: string; everyMinutes: number; startedAt?: string; finishedAt?: string; succeededAt?: string; failure: string }
export interface Numbers { accounts?: number; newAccounts?: number; members: number; newMembers: number; active?: number }
/** A member's link that brought in more people in a day than most would: whose it is, and how many. Nothing is stopped by it. */
export interface BusyLink { by: string; joined: number }
/** The mailbox behind an address the site gives out. `unread` is absent when it couldn't be read. */
export interface Mailbox { address: string; state: Read; unread?: number }
export interface Site { version: string; runningSince: string; checks: Check[]; jobs: Job[]; pending?: { asking: number; waiting: number; changes: number; reports?: number }; busyLinks?: BusyLink[]; numbers?: Numbers; mailboxes?: Mailbox[] }

/** A message someone in its conversation asked us to look at. `room` is absent for a private one. */
export interface Reported { message: number; text: string; at: string; by: string; byName: string; room?: string; reportedBy: string[]; reportedAt: string }

export interface DayOpened { day: string; signedIn: number; notSignedIn: number }
export interface Failed { what: string; status: number; count: number; lastAt: string }
/** Sign-ins that came back from Entra in thirty days, and lately: in the last day. */
export interface SignIns { finished: number; unfinished: number; lastUnfinishedAt?: string; finishedLately: number; unfinishedLately: number }
export interface Traffic { days: DayOpened[]; failures: Failed[]; signIns: SignIns; typicalMs?: number; slowMs?: number }
export interface TrafficRead { state: Read; traffic?: Traffic }

export const ADMIN = '/admin';
export const PEOPLE = '/admin/people';
export const INVITATIONS = '/admin/invitations';
export const SURVEYS = '/admin/surveys';
export const REPORTS = '/admin/reports';
/** Where a shared mailbox is read: Outlook, for whoever has been given it. */
export const mailboxHref = (address: string): string => `https://outlook.office.com/mail/${address}/`;
export const personHref = (id: string): string => `${PEOPLE}/${id}`;
export const surveyHref = (slug: string): string => `${SURVEYS}/${slug}`;

/** What to call someone: the name they go by here, or the one on their account. */
export const nameOf = ({ account, membership }: Person): string =>
  (membership?.state === 'member' ? membership.name : '') || account?.name || membership?.name || account?.email || membership?.email || 'No name';
export const emailOf = ({ account, membership }: Person): string => account?.email || membership?.email || '';

export const SIGNS_IN_WITH: Record<Account['signsInWith'], string> = {
  email: 'A code by email', google: 'Google', apple: 'Apple', euthyna: 'Project Euthyna work account', microsoft: 'Microsoft work account', other: 'Something else',
};

export type Standing = 'member' | 'waiting' | 'none';
/** Where someone stands: in, waiting for something to be done, or neither. */
export const standingOf = ({ membership }: Person): Standing =>
  membership?.state === 'member' ? 'member' : membership?.state === 'asking' || membership?.state === 'code' ? 'waiting' : 'none';

/** What is out of step between the two records, in a sentence, or null when they agree. Nothing is said of accounts that couldn't be read. */
export function outOfStep(person: Person, directory: Read): string | null {
  if (directory !== 'ok' || !person.membership) return null;
  if (!person.account) return 'There’s no account in Entra behind this, so nobody can sign in to it.';
  if (person.membership.state === 'member' && !person.account.enabled) return 'A member here, but the account is turned off in Entra.';
  return null;
}

/** The people a search and a filter leave, the newest account first. */
export function found(everyone: Person[], asked: string, only: 'all' | Standing): Person[] {
  const words = asked.toLowerCase().split(/\s+/).filter(Boolean);
  const when = (p: Person): string => p.account?.createdAt ?? p.membership?.memberAt ?? p.membership?.askedAt ?? '';
  return everyone
    .filter((p) => only === 'all' || standingOf(p) === only)
    .filter((p) => {
      const about = `${nameOf(p)} ${p.account?.name ?? ''} ${emailOf(p)} ${p.membership?.unit ?? ''}`.toLowerCase();
      return words.every((word) => about.includes(word));
    })
    .sort((a, b) => when(b).localeCompare(when(a)));
}

export type Health = 'good' | 'waiting' | 'bad';
export interface JobSays { health: Health; says: string }

/** How a job is doing. One is late once it has gone three turns without a run that worked. */
export function jobSays(job: Job, now: Date, runningSince: string): JobSays {
  const late = 3 * job.everyMinutes * 60_000;
  const since = (at: string): number => now.getTime() - new Date(at).getTime();
  if (job.failure) return { health: 'bad', says: 'Its last run failed' };
  if (job.startedAt && (!job.finishedAt || job.finishedAt < job.startedAt)) {
    return since(job.startedAt) > late ? { health: 'bad', says: 'Started and hasn’t finished' } : { health: 'good', says: 'Running now' };
  }
  if (!job.succeededAt) return since(runningSince) > late ? { health: 'bad', says: 'Hasn’t run' } : { health: 'waiting', says: 'Hasn’t run yet' };
  return since(job.succeededAt) > late ? { health: 'bad', says: 'Late' } : { health: 'good', says: 'Running on time' };
}

export const JOBS: Record<string, { name: string; line: string }> = {
  'keep-archive': { name: 'Archive', line: 'Brings the search in step with the documents' },
  'trim-log': { name: 'Submission log', line: 'Drops lines older than 90 days' },
};
/** Whether nobody can get in. One or two that don't finish are people who changed their mind; three in a day with none that did is likely the site. */
export const nobodyGetsIn = ({ finishedLately, unfinishedLately }: SignIns): boolean => finishedLately === 0 && unfinishedLately >= 3;

/** What to call a part of the site that failed. Any other goes by its address. */
export const PARTS: Record<string, string> = { '/signin-oidc': 'Coming back from signing in' };
export const CHECKS: Record<Check['name'], { name: string; line: string }> = {
  database: { name: 'Database', line: 'Members, messages and surveys' },
  directory: { name: 'Entra', line: 'The accounts people sign in with' },
  documents: { name: 'Documents', line: 'What Governance and the archive show' },
};

/** The last thirty days, each one there whether or not anything was opened on it. `today` is a day as it is kept: 2030-01-31. */
export function thirtyDays(days: DayOpened[], today: string): DayOpened[] {
  const by = new Map(days.map((d) => [d.day, d]));
  const last = new Date(`${today}T12:00:00Z`).getTime();
  return Array.from({ length: 30 }, (_, at) => {
    const day = new Date(last - (29 - at) * 86_400_000).toISOString().slice(0, 10);
    return by.get(day) ?? { day, signedIn: 0, notSignedIn: 0 };
  });
}

/** A round number at or over the most there is, for the top of the chart. */
export function topOf(most: number): number {
  if (most <= 4) return 4;
  const step = 10 ** Math.floor(Math.log10(most));
  return [1, 2, 4, 5, 10].map((n) => n * step).find((n) => n >= most) ?? most;
}

/** Today in Seattle, as days are kept. */
export const seattleDay = (at: Date): string => at.toLocaleDateString('en-CA', { timeZone: 'America/Los_Angeles' });
