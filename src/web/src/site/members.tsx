// What a page for members does with whoever comes: someone not signed in is
// asked to, someone who is not a member yet finds the way to become one, a
// new member chooses what neighbors see of them, and a member gets the page.

import { notFound, redirect } from 'next/navigation';
import type { ReactNode } from 'react';
import type { Me } from '../api';
import { readMembership, readProfile, whoIsHere } from '../server/api';
import { Join } from './Join';
import { Page } from './Page';
import { ProfileForm } from './ProfileForm';

/**
 * `path` is the page's own address, `may` whether the page is there for this
 * account at all, and `feature` its name as a sentence starts with it.
 * `fill` is the page's own, for one that takes the whole window.
 */
export async function forMembers(
  path: string, feature: string, may: (me: Me) => boolean, page: (me: Me) => Promise<ReactNode>, fill = false,
): Promise<ReactNode> {
  const me = await whoIsHere();
  if (!me) redirect(`/signin?return=${encodeURIComponent(path)}`);
  if (!may(me)) notFound();
  const mine = await readMembership();
  if (!mine) notFound();
  if (mine.state !== 'member') return <Page me={me}><Join mine={mine} feature={feature} email={me.email} /></Page>;
  if (!mine.welcomed) {
    const profile = await readProfile();
    if (profile) return <Page me={me}><ProfileForm arrived={profile} first /></Page>;
  }
  return <Page me={me} fill={fill}>{await page(me)}</Page>;
}
