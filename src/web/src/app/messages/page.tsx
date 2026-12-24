import type { Metadata } from 'next';
import { readMessages } from '../../server/api';
import { forMembers } from '../../site/members';
import { Messages } from './Messages';

export const metadata: Metadata = { title: 'Messages · Inside Escala' };

// Needs an invitation code. Someone signed in who has not entered one finds
// the door, and someone not signed in is told what is here.
export default async function MessagesPage({ searchParams }: { searchParams: Promise<{ c?: string }> }) {
  return forMembers('/messages', 'Messages', (me) => me.messages, async () => {
    const [listing, { c }] = await Promise.all([readMessages(), searchParams]);
    return <Messages arrived={listing} first={typeof c === 'string' ? c : null} />;
  }, true, 'Talk with your neighbors at Escala.');
}
