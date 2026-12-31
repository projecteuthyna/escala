// What a page asks the .NET service while it is being drawn on the server,
// as the person whose request it is: their cookies go along.
import 'server-only';
import { cookies } from 'next/headers';
import type { People, Reported, Site } from '../admin';
import type { Asked, GoodToKnow, HomeQuestion, Listed, Me, OfficialPage, Overview, RolePage, SurveyResults } from '../api';
import type { Answer, Paper } from '../archive';
import type { Listed as Meet, Meeting } from '../meetings';
import type { Kept, Mine, Profile, SignUpLink, Standing } from '../membership';
import type { Listed as Told, Story } from '../news';
import type { Card, Listing, RoomPage, StandingRoom } from '../messages';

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

/** The surveys this person may know of. */
export const listSurveys = async (): Promise<Listed[]> => (await ask<Listed[]>('/api/surveys')) ?? [];

/** The home page's question, or null when there is none. */
export const readQuestion = (): Promise<HomeQuestion | null> => ask<HomeQuestion>('/api/question');

/** What the home page says is good to know today, or null when there is nothing. */
export const readGoodToKnow = (): Promise<GoodToKnow | null> => ask<GoodToKnow>('/api/good-to-know');

/** The rooms the site keeps. */
export const listRooms = async (): Promise<StandingRoom[]> => (await ask<StandingRoom[]>('/api/rooms')) ?? [];

/** One survey, or null where there is none by that name for this person. */
export const findSurvey = (slug: string): Promise<Asked | null> => ask<Asked>(`/api/surveys/${encodeURIComponent(slug)}`);

export const readOverview = (): Promise<Overview | null> => ask<Overview>('/api/results');

export const readSurveyResults = (slug: string): Promise<SurveyResults | null> => ask<SurveyResults>(`/api/results/surveys/${encodeURIComponent(slug)}`);

/** The section's overview as it is kept, or null where there is none. */
export const readOverviewOfGovernance = (): Promise<unknown> => ask<unknown>('/api/governance/how-it-works');

/** One of our own governance pages, or null where there is none for this person. */
export const readRole = (slug: string): Promise<RolePage | null> => ask<RolePage>(`/api/governance/roles/${encodeURIComponent(slug)}`);

/** The Declaration or the Bylaws, or null where there is none for this person. */
export const readGoverningDocument = (slug: string): Promise<OfficialPage | null> => ask<OfficialPage>(`/api/governance/documents/${encodeURIComponent(slug)}`);

/** The list of rules as it is kept, or null where there is none for this person. */
export const readRuleList = (): Promise<unknown> => ask<unknown>('/api/governance/rules');

/** One rule, or null where there is none by that name for this person. */
export const readRule = (slug: string): Promise<OfficialPage | null> => ask<OfficialPage>(`/api/governance/rules/${encodeURIComponent(slug)}`);

/** The Board's meetings, as anyone may know of them, in order. */
export const listMeetings = async (): Promise<Meet[]> => (await ask<Meet[]>('/api/governance/meetings')) ?? [];

/** One meeting as a member sees it, or null for anyone else. */
export const readMeeting = (date: string): Promise<Meeting | null> => ask<Meeting>(`/api/governance/meetings/${encodeURIComponent(date)}`);

/** The archive's documents from the meetings, the newest first, or null for someone who is not a member. */
export const listPapers = (): Promise<Paper[] | null> => ask<Paper[]>('/api/governance/archive');

/** What the archive has on something, or null when it couldn't be searched. */
export const searchArchive = (asked: string): Promise<Answer | null> => ask<Answer>(`/api/governance/archive/search?q=${encodeURIComponent(asked)}`);

/** The stories in News, the newest first, or null for someone who is not a member. */
export const listNews = (): Promise<Told[] | null> => ask<Told[]>('/api/news');

/** One story, or null where there is none by that name for this person. */
export const readStory = (slug: string): Promise<Story | null> => ask<Story>(`/api/news/${encodeURIComponent(slug)}`);

/** This person's conversations, or null where messages are not for them. */
export const readMessages = (): Promise<Listing | null> => ask<Listing>('/api/messages');

/** What this person sees of a neighbor, or null where there is no such neighbor. */
export const readNeighbor = (id: string): Promise<Card | null> => ask<Card>(`/api/messages/people/${encodeURIComponent(id)}`);

/** A room's page, or null where there is no such room for this person. */
export const readRoom = (id: string): Promise<RoomPage | null> => ask<RoomPage>(`/api/messages/rooms/${encodeURIComponent(id)}`);

/** Where this person's membership stands, or null where membership is not for them. */
export const readMembership = (): Promise<Mine | null> => ask<Mine>('/api/membership');

/** Whether an invitation can still be used and who it is from, or null when the service doesn't answer. */
export const readInvitation = (code: string): Promise<Standing | null> => ask<Standing>(`/api/invitations/${encodeURIComponent(code)}`);

/** The link this member passes to neighbors, or null for someone who is not one. */
export const readSignUpLink = (): Promise<SignUpLink | null> => ask<SignUpLink>('/api/membership/link');

/** What this member keeps about themselves, or null for someone who is not one. */
export const readProfile = (): Promise<Profile | null> => ask<Profile>('/api/membership/profile');

/** What whoever keeps the membership works from, or null for anyone else. */
export const readKept = (): Promise<Kept | null> => ask<Kept>('/api/membership/kept');

/** Everyone with an account or a membership, or null for anyone but an admin. */
export const readPeople = (): Promise<People | null> => ask<People>('/api/admin/people');

/** One of them, or null where there is nobody by that id. */
export const readPerson = (id: string): Promise<People | null> => ask<People>(`/api/admin/people/${encodeURIComponent(id)}`);

/** How the site is doing, or null for anyone but an admin. */
export const readSite = (): Promise<Site | null> => ask<Site>('/api/admin/site');

/** The reported messages still to be looked at, or null for anyone but an admin. */
export const readReports = (): Promise<Reported[] | null> => ask<Reported[]>('/api/admin/reports');

/** The version the service was built from, or null when it doesn't answer. */
export async function apiVersion(): Promise<string | null> {
  try {
    const response = await fetch(`${api}/healthz`, { cache: 'no-store' });
    return response.ok ? ((await response.json()) as { version: string }).version : null;
  } catch {
    return null;
  }
}
