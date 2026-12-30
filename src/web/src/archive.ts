// The archive in Governance: the documents of the meetings there have been,
// and what a search of them and the governing documents finds.

/** The kinds of meeting documents are from, and the governing documents. */
export type From = 'board' | 'special' | 'organizational' | 'annual' | 'budget' | 'governing';

/** A meeting's document. One that is `blocked` is listed and can't be opened. */
export interface Paper { id: string; title: string; date: string; kind: From; blocked?: boolean }

/** A passage a search found. A meeting's has a date; a governing document's has the address it is at. */
export interface Found { document: string; title: string; date?: string; kind: From; href?: string; page?: number; heading?: string; body: string }

/** What a search answers with. `words` says only the words were looked for, not the meaning. */
export interface Answer { found: Found[]; words: boolean }

/** The longest thing that can be asked. */
export const LONGEST = 300;

export const ARCHIVE_HREF = '/governance/archive';
export const yearHref = (year: string): string => `${ARCHIVE_HREF}?year=${year}`;

/** Where a meeting's document is, open at a page where one is given. */
export const paperHref = (id: string, page?: number): string => `/api/governance/archive/files/${encodeURIComponent(id)}${page && page > 1 ? `#page=${page}` : ''}`;

const NAMES: Record<From, string> = {
  board: 'Board meeting', special: 'Special Board meeting', organizational: 'Organizational meeting', annual: 'Annual meeting', budget: 'Budget meeting', governing: 'Governing document',
};
export const meetingName = (kind: From): string => NAMES[kind] ?? 'Meeting';

/** 'September 15, 2026' and 'Sep 15'. */
const said = (date: string, how: Intl.DateTimeFormatOptions): string => new Date(`${date}T12:00:00Z`).toLocaleDateString('en-US', { ...how, timeZone: 'UTC' });
export const fullDay = (date: string): string => said(date, { year: 'numeric', month: 'long', day: 'numeric' });
export const shortDay = (date: string): string => said(date, { month: 'short', day: 'numeric' });

/** The years there are documents from, the newest first. */
export const yearsOf = (papers: readonly Paper[]): string[] => [...new Set(papers.map((each) => each.date.slice(0, 4)))].sort().reverse();

export interface Held { date: string; kind: From; papers: Paper[] }

/** A year's meetings, each with its documents, in the order the documents came. */
export function meetingsIn(papers: readonly Paper[], year: string): Held[] {
  const held = new Map<string, Held>();
  for (const paper of papers) {
    if (!paper.date.startsWith(`${year}-`)) continue;
    const key = `${paper.date} ${paper.kind}`;
    const meeting = held.get(key) ?? { date: paper.date, kind: paper.kind, papers: [] };
    meeting.papers.push(paper);
    held.set(key, meeting);
  }
  return [...held.values()];
}

/** The documents of the meeting on a day that a page is about. The annual meeting's are its own; a budget meeting has no page yet. */
export const papersOf = (papers: readonly Paper[], date: string, kind: string): Paper[] =>
  papers.filter((each) => each.date === date && (kind === 'annual' ? each.kind === 'annual' : kind === 'board' && ['board', 'special', 'organizational'].includes(each.kind)));
