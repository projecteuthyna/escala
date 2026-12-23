import type { Metadata } from 'next';
import { readMessages } from '../../server/api';
import { forMembers } from '../../site/members';
import { Messages } from './Messages';

export const metadata: Metadata = { title: 'Messages · Inside Escala' };

// For members, among the accounts that may use messages while they are being
// tried out. Anyone else signed in finds nothing here, and someone not signed
// in is asked to.
export default async function MessagesPage({ searchParams }: { searchParams: Promise<{ c?: string }> }) {
  return forMembers('/messages', 'Messages are', (me) => me.messages, async () => {
    const [listing, { c }] = await Promise.all([readMessages(), searchParams]);
    return <Messages arrived={listing} first={typeof c === 'string' ? c : null} />;
  }, true);
}
