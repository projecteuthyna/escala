// What an app for the people inside does with whoever comes. Someone not
// signed in, or signed in without having entered an invitation code, finds the
// app's front with a door on it. A member gets the page, except that what is
// in Messages is for members who have turned it on: anyone else is asked to first.

import { notFound } from 'next/navigation';
import type { ReactNode } from 'react';
import type { Me } from '../api';
import { readMembership, readProfile, whoIsHere } from '../server/api';
import { Band, Opening, Page as Front } from '../../design/components/index.js';
import { Door } from './Door';
import { Page } from './Page';
import { TurnOnMessages } from './TurnOnMessages';

/** What anyone sees of an app: its name, a headline, a line about it, and what the door says. */
export interface Public { name: string; title: string; line?: string; door: string }

export const MESSAGES: Public = { name: 'Messages', title: 'Talk with your neighbors.', line: 'One to one, or in a room for a group.', door: 'Come on in.' };
export const INVITE: Public = { name: 'Invite a neighbor', title: 'Neighbors bring neighbors.', door: 'Come on in.' };
export const PROFILE: Public = { name: 'Profile', title: 'You choose what neighbors see.', door: 'Come on in.' };

/**
 * `path` is the page's own address, and `front` the app it is part of, as
 * anyone sees it. `fill` is the page's own, for one that takes the whole window.
 */
export async function forMembers(
  path: string, front: Public, page: (me: Me) => Promise<ReactNode>, fill = false,
): Promise<ReactNode> {
  const me = await whoIsHere();
  const mine = me ? await readMembership() : null;
  if (me && !mine) notFound();
  if (!me || mine?.state !== 'member') {
    return (
      <Page me={me} asks={front === MESSAGES}>
        <Band className={front === INVITE ? 'invite-band' : undefined} title={front.name} />
        <Front className="front" opening={<Opening title={front.title}>{front.line}</Opening>} aside={<Door mine={mine} path={path} title={front.door} />} />
      </Page>
    );
  }
  if (front === MESSAGES && !me.messages) {
    const profile = await readProfile();
    if (!profile) notFound();
    return <Page me={me}><TurnOnMessages arrived={profile} /></Page>;
  }
  return <Page me={me} fill={fill}>{await page(me)}</Page>;
}
