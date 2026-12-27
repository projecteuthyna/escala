// What an app for the people inside does with whoever comes. Someone not
// signed in, or signed in without having entered an invitation code, finds the
// app's front with a door on it. Someone who has just come in says who they
// are to their neighbors, and after that they get the page.

import { notFound } from 'next/navigation';
import type { ReactNode } from 'react';
import type { Me } from '../api';
import { readMembership, readProfile, whoIsHere } from '../server/api';
import { Band, Opening, Page as Front } from '../../design/components/index.js';
import { Door } from './Door';
import { FirstTime } from './FirstTime';
import { Page } from './Page';

/** What anyone sees of an app: its name, a headline, a line about it, and what the door says. */
export interface Public { name: string; title: string; line?: string; door: string }

export const MESSAGES: Public = { name: 'Messages', title: 'Talk with your neighbors.', line: 'One to one, or in a room for a group.', door: 'Come on in.' };
export const PROFILE: Public = { name: 'Profile', title: 'Neighbors see your profile.', door: 'Come on in.' };

/**
 * `path` is the page's own address, `front` what anyone sees there, and `may`
 * whether the page is there for this account at all. `fill` is the page's own,
 * for one that takes the whole window.
 */
export async function forMembers(
  path: string, front: Public, may: (me: Me) => boolean, page: (me: Me) => Promise<ReactNode>, fill = false,
): Promise<ReactNode> {
  const me = await whoIsHere();
  if (me && !may(me)) notFound();
  const mine = me ? await readMembership() : null;
  if (me && !mine) notFound();
  if (!me || mine?.state !== 'member') {
    return (
      <Page me={me}>
        <Band title={front.name} />
        <Front className="front" opening={<Opening title={front.title}>{front.line}</Opening>} aside={<Door mine={mine} path={path} title={front.door} />} />
      </Page>
    );
  }
  if (!mine.welcomed) {
    const profile = await readProfile();
    if (profile) return <FirstTime arrived={profile} />;
  }
  return <Page me={me} fill={fill}>{await page(me)}</Page>;
}
