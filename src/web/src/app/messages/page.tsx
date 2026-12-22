import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { readMessages, whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';
import { Messages } from './Messages';

export const metadata: Metadata = { title: 'Messages · Inside Escala' };

// For the accounts that may use messages while they are being tried out.
// Anyone else signed in finds nothing here, and someone not signed in is
// asked to.
export default async function MessagesPage({ searchParams }: { searchParams: Promise<{ c?: string }> }) {
  const me = await whoIsHere();
  if (!me) redirect('/signin?return=%2Fmessages');
  if (!me.messages) notFound();
  const [listing, { c }] = await Promise.all([readMessages(), searchParams]);
  return (
    <Page me={me} fill>
      <Messages arrived={listing} first={typeof c === 'string' ? c : null} />
    </Page>
  );
}
