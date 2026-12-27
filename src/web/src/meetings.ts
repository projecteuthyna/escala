// The Board's meetings: what the service says of them, and where each stands
// on the building's own clock.

/** What anyone may know of a meeting. `date` is '2027-01-12' and `time` is '17:00', in Seattle. */
export interface Listed { date: string; time: string; agenda: boolean; zoom: boolean; minutes: boolean }

export interface Item { title: string; note?: string; speak?: boolean; outcome?: string }
export interface Zoom { link: string; number: string; passcode: string; phone: string }

/** What a member sees of a meeting. `usual` says the agenda is the one meetings have until their own is out. */
export interface Meeting {
  place: string; earlier?: string; parts: Array<{ title: string; text: string }>; agenda: Item[]; usual: boolean;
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

export function stageOf({ date, time }: Pick<Listed, 'date' | 'time'>, now: Date): Stage {
  const { day, minutes } = clock(now);
  if (date !== day) return date < day ? 'over' : 'before';
  const [hour = 0, minute = 0] = time.split(':').map(Number);
  return minutes < (hour + HOURS_ON) * 60 + minute ? 'today' : 'over';
}

/** The meeting Governance opens on: the next one, or the last there was. */
export const nextOf = (list: readonly Listed[], now: Date): Listed | undefined => list.find((each) => stageOf(each, now) !== 'over') ?? list.at(-1);

/** The meetings on the row of dates: the last one there was, the ones to come, and the one that is open. */
export function onTheRow(list: readonly Listed[], now: Date, open?: string): Listed[] {
  const last = list.filter((each) => stageOf(each, now) === 'over').at(-1);
  return list.filter((each) => each === last || each.date === open || stageOf(each, now) !== 'over');
}

export const meetingHref = (date: string): string => `/governance/meetings/${date}`;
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

/** What a meeting's card says under its name. */
export function lineOf(meeting: Listed, now: Date): string {
  const stage = stageOf(meeting, now);
  if (stage === 'over') return meeting.minutes ? 'The minutes are in' : 'Minutes to come';
  return stage === 'today' ? `Today, ${hourOf(meeting.time)}` : hourOf(meeting.time);
}
