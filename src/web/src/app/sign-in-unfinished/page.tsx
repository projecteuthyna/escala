import type { Metadata } from 'next';
import { redirect } from 'next/navigation';
import { pageToGoTo, signInPath, signUpPath } from '../../membership';
import { whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';
import { Unfinished } from './Unfinished';

export const metadata: Metadata = { title: 'Sign-in didn’t finish · Inside Escala', robots: { index: false } };

// Where the .NET service sends someone who came back from signing in without
// having signed in. Someone who is signed in after all goes on to the page.
export default async function UnfinishedPage({ searchParams }: { searchParams: Promise<{ return?: string | string[]; create?: string | string[] }> }) {
  const asked = await searchParams;
  const to = pageToGoTo(asked.return, '/');
  if (await whoIsHere()) redirect(to);
  return <Page plain><Unfinished again={asked.create === undefined ? signInPath(to) : signUpPath(to)} /></Page>;
}
