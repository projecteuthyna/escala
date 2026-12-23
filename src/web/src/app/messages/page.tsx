import type { Metadata } from 'next';
import { readMessages } from '../../server/api';
import { forMembers } from '../../site/members';
import { Messages } from './Messages';

export const metadata: Metadata = { title: 'Messages · Inside Escala' };

// For members. Someone signed in who is not one yet finds the way to become
// one, and someone not signed in is told what is here.
export default async function MessagesPage({ searchParams }: { searchParams: Promise<{ c?: string }> }) {
  return forMembers('/messages', 'Messages are', (me) => me.messages, async () => {
    const [listing, { c }] = await Promise.all([readMessages(), searchParams]);
    return <Messages arrived={listing} first={typeof c === 'string' ? c : null} />;
  }, true, 'Sign in to talk with your neighbors at Escala.');
}
