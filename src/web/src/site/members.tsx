// What an app that needs an invitation code does with whoever comes: someone
// not signed in is told what the app is and asked to, someone who has not
// entered a code finds the door, someone who has just entered one chooses
// what neighbors see of them, and after that they get the page.

import { notFound, redirect } from 'next/navigation';
import type { ReactNode } from 'react';
import type { Me } from '../api';
import { readMembership, readProfile, whoIsHere } from '../server/api';
import { Button } from '../../design/components/index.js';
import { Door } from './Door';
import { Page, Scrollwork } from './Page';
import { ProfileForm } from './ProfileForm';

/**
 * `path` is the page's own address, `may` whether the page is there for this
 * account at all, and `feature` the app's name as it ends a sentence.
 * `fill` is the page's own, for one that takes the whole window. `invite` is
 * what signing in is for, said to someone who has not: a page without it sends
 * them straight to sign in.
 */
export async function forMembers(
  path: string, feature: string, may: (me: Me) => boolean, page: (me: Me) => Promise<ReactNode>, fill = false, invite?: string,
): Promise<ReactNode> {
  const me = await whoIsHere();
  const signIn = `/signin?return=${encodeURIComponent(path)}`;
  if (!me) {
    if (!invite) redirect(signIn);
    return (
      <Page>
        <main className="welcome door">
          <Scrollwork at="top" />
          <div className="welcome-text">
            <h1>Sign in to use {feature}.</h1>
            <p>{invite}</p>
            <Button size="lg" href={signIn}>Sign in</Button>
            <p className="door-aside">New here? <Button variant="link" href={signIn}>Create an account</Button></p>
          </div>
          <Scrollwork at="bottom" />
        </main>
      </Page>
    );
  }
  if (!may(me)) notFound();
  const mine = await readMembership();
  if (!mine) notFound();
  if (mine.state !== 'member') return <Page me={me}><Door mine={mine} feature={feature} /></Page>;
  if (!mine.welcomed) {
    const profile = await readProfile();
    if (profile) return <Page me={me}><ProfileForm arrived={profile} first /></Page>;
  }
  return <Page me={me} fill={fill}>{await page(me)}</Page>;
}
