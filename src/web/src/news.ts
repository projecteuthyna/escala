// The stories in News: what the service says of them, and what a page works
// out from a story for the day it is read.

import { dayOf } from './meetings';

export const NEWS_HREF = '/news';

/** A story in the list. `parts` are the titles of its pieces, and `letter` says it has one to read, and `new` that it came out since this person last opened News. */
export interface Listed { slug: string; day: string; source: string; glyph: string; headline: string; line?: string; parts: string[]; letter: boolean; new: boolean; draft: boolean }

export interface Contact { name: string; role?: string; email?: string; phone?: string }
/** Something with a date. `until` is its last day, where it runs for more than one. */
export interface Dated { on: string; title: string; until?: string; time?: string; place?: string; note?: string; page?: string }
export interface OnDuty { on: string; names: string[] }

export type Piece =
  | { kind: 'text'; title?: string; words: string[]; contacts?: Contact[] }
  | { kind: 'letter'; words: string[]; headings?: string[]; signed?: string[] }
  | { kind: 'dates'; title: string; dates: Dated[] }
  | { kind: 'schedule'; title: string; days: OnDuty[] }
  | { kind: 'contacts'; title: string; contacts: Contact[] };

export interface Story { slug: string; day: string; source: string; headline: string; line?: string; pieces: Piece[]; documents: string[]; draft: boolean }

/** How many titled parts a story has before it says at the top, and in the list, what they are. */
const MANY = 4;

/** The parts to list, or none where the story is short enough to just read. */
export const partsToList = (titles: readonly string[]): readonly string[] => (titles.length >= MANY ? titles : []);

export const storyHref = (slug: string): string => `${NEWS_HREF}/${slug}`;
export const documentHref = (slug: string, at: number): string => `/api${storyHref(slug)}/documents/${at}`;
/** A paragraph with the email addresses in it apart from the rest, which come at the odd places. */
export const byAddress = (words: string): string[] => words.split(/([\w.+-]+@[\w-]+(?:\.[\w-]+)+)/);

/** A part's name in an address: 'Stairwell access' is stairwell-access. */
export const partId = (title: string): string => title.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'part';

/** The day after one, or the one so many days on. */
export function daysOn(date: string, days: number): string {
  const day = new Date(`${date}T12:00:00Z`);
  day.setUTCDate(day.getUTCDate() + days);
  return day.toISOString().slice(0, 10);
}

/** 'December 18', with its year when that isn't this one. */
export const dayIn = (date: string, today: string): string => (date.slice(0, 4) === today.slice(0, 4) ? dayOf(date) : `${dayOf(date)}, ${date.slice(0, 4)}`);

/** When a story came out: 'Today', or its day. */
export const outOn = (day: string, today: string): string => (day === today ? 'Today' : dayIn(day, today));

export const sourceOf = (source: string): string | null => (source === 'management' ? 'From management' : null);

const lastDay = ({ on, until }: Dated): string => until ?? on;
export const isOver = (each: Dated, today: string): boolean => lastDay(each) < today;

/** What is still to come, the soonest first, and what is over, the latest first. */
export function sorted(dates: readonly Dated[], today: string): { coming: Dated[]; over: Dated[] } {
  const coming = dates.filter((each) => !isOver(each, today)).sort((a, b) => a.on.localeCompare(b.on));
  return { coming, over: dates.filter((each) => isOver(each, today)).sort((a, b) => lastDay(b).localeCompare(lastDay(a))) };
}

/** What stands under something with a day of its own, beside its number: 'Tomorrow, 5 PM, Wine Cave'. */
export const detailOf = ({ on, time, place, note }: Dated, today: string): string =>
  [on === today ? 'Today' : on === daysOn(today, 1) ? 'Tomorrow' : null, time, place, note].filter(Boolean).join(', ');

/** When something is on, in words: 'Until December 26', 'January 5 to January 9' or 'December 25'. */
export function whenOf(each: Dated, today: string): string {
  const { on, until, time, note } = each;
  if (isOver(each, today)) return until ? `Ended ${dayIn(until, today)}` : dayIn(on, today);
  const days = !until ? (on === today ? 'Today' : dayIn(on, today)) : on <= today ? `Until ${dayIn(until, today)}` : `${dayIn(on, today)} to ${dayIn(until, today)}`;
  return [days, time, note].filter(Boolean).join(', ');
}

/** The day a schedule opens on: today, or the nearest there is to it. */
export function openOn(days: readonly OnDuty[], today: string): string {
  const all = days.map((each) => each.on).sort();
  return all.find((each) => each >= today) ?? all.at(-1) ?? today;
}

/** 'Ada, Grace and Linus'. */
export const namesOf = (names: readonly string[]): string => new Intl.ListFormat('en-US').format(names).replace(/, and /, ' and ');
