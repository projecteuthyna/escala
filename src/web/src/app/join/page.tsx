import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { pageToGoTo } from '../../membership';
import { readMembership, whoIsHere } from '../../server/api';
import { Invitation } from '../../site/Invitation';
import { EnterCode } from './EnterCode';

export const metadata: Metadata = { title: 'Create an account · Inside Escala', robots: { index: false } };

// Where someone without an invitation's link begins an account. The code comes
// first, so nobody makes an account they can't use.
export default async function CreatePage({ searchParams }: { searchParams: Promise<{ to?: string | string[] }> }) {
  const to = pageToGoTo((await searchParams).to);
  const me = await whoIsHere();
  if (me) {
    const mine = await readMembership();
    if (!mine) notFound();
    if (mine.state === 'member') redirect(to);
  }
  return <Invitation><EnterCode to={to} signedIn={me !== null} /></Invitation>;
}
