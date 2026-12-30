// The dates in Governance: Board meetings, the annual meeting, and the day
// nominations close. What the service says of them, and where each stands
// on the building's own clock.

export type Kind = 'board' | 'annual' | 'nominations';

/** What anyone may know of a date. `date` is '2027-01-12' and `time` is '17:00', in Seattle, once there is one. */
export interface Listed { date: string; kind: Kind; time?: string | null; line?: string | null; agenda: boolean; zoom: boolean; minutes: boolean }

export interface Item { title: string; note?: string; speak?: boolean; outcome?: string }
export interface Zoom { link: string; number: string; passcode: string; phone: string }

/** What a member sees of a meeting. `usual` says the agenda is the one meetings have until their own is out. */
export interface Meeting {
  place?: string; email?: string; form: boolean; package: boolean; earlier?: string; parts: Array<{ title: string; text?: string; items?: Item[] }>; agenda: Item[]; usual: boolean;
  decided?: Item[]; raised?: string; zoom?: Zoom; mayChange: boolean;
}

export type Stage = 'before' | 'today' | 'over';

/** How long after it starts a meeting is still on. */
const HOURS_ON = 3;

const seattle = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Los_Angeles', hourCycle: 'h23', year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit',
});

/** The day in Seattle, and the minutes since its midnight. */
function clock(now: Date): { day: string; minutes: number } {
  const part = Object.fromEntries(seattle.formatToParts(now).map((each) => [each.type, each.value]));
  return { day: `${part.year}-${part.month}-${part.day}`, minutes: Number(part.hour) * 60 + Number(part.minute) };
}

/** The day it is in Seattle, as '2027-01-12'. */
export const todayOf = (now: Date): string => clock(now).day;

export function stageOf({ date, kind, time }: Pick<Listed, 'date' | 'kind' | 'time'>, now: Date): Stage {
  const { day, minutes } = clock(now);
  if (date !== day) return date < day ? 'over' : 'before';
  if (!time) return 'today';
  const [hour = 0, minute = 0] = time.split(':').map(Number);
  // Nominations are over the minute they close.
  return minutes < (hour + (kind === 'nominations' ? 0 : HOURS_ON)) * 60 + minute ? 'today' : 'over';
}

/** The date Governance opens on: the next one, or the last there was. */
export const nextOf = (list: readonly Listed[], now: Date): Listed | undefined => list.find((each) => stageOf(each, now) !== 'over') ?? list.at(-1);

/** The row of dates: the last meeting there was, what is to come, and the one that is open. */
export function onTheRow(list: readonly Listed[], now: Date, open?: string): Listed[] {
  const last = list.filter((each) => each.kind !== 'nominations' && stageOf(each, now) === 'over').at(-1);
  return list.filter((each) => each === last || each.date === open || stageOf(each, now) !== 'over');
}

/** The next dates there are, three at most. */
export const comingUp = (list: readonly Listed[], now: Date): Listed[] => list.filter((each) => stageOf(each, now) !== 'over').slice(0, 3);

export const meetingHref = (date: string): string => `/governance/meetings/${date}`;
export const formHref = (date: string): string => `/api${meetingHref(date)}/form`;
export const packageHref = (date: string): string => `/api${meetingHref(date)}/package`;
export const calendarHref = (date: string): string => `/api${meetingHref(date)}/calendar`;

const said = (date: string, how: Intl.DateTimeFormatOptions): string => new Date(`${date}T12:00:00Z`).toLocaleDateString('en-US', { ...how, timeZone: 'UTC' });
/** 'January 12', 'Tuesday' and 'Jan'. */
export const dayOf = (date: string): string => said(date, { month: 'long', day: 'numeric' });
export const weekdayOf = (date: string): string => said(date, { weekday: 'long' });
export const monthOf = (date: string): string => said(date, { month: 'short' });

/** '17:00' as '5:00 PM'. */
export function hourOf(time: string): string {
  const [hour = 0, minute = 0] = time.split(':').map(Number);
  return `${hour % 12 || 12}:${String(minute).padStart(2, '0')} ${hour < 12 ? 'AM' : 'PM'}`;
}

export const nameOf = (kind: Kind): string => ({ board: 'Board meeting', annual: 'Annual meeting', nominations: 'Nominations' })[kind];

/** What a date's card says under its name. */
export function lineOf(meeting: Listed, now: Date): string {
  const stage = stageOf(meeting, now);
  const hour = meeting.time ? hourOf(meeting.time) : null;
  if (meeting.kind === 'nominations') {
    if (stage === 'over') return 'Closed';
    return ['Close', stage === 'today' ? 'today' : null, hour ? `at ${hour}` : null].filter(Boolean).join(' ');
  }
  if (stage === 'over') return meeting.minutes ? 'The minutes are in' : 'Minutes to come';
  if (stage === 'today') return hour ? `Today, ${hour}` : 'Today';
  return hour ?? 'Time to come';
}
