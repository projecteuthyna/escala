import type { Metadata } from 'next';
import { readMessages } from '../../server/api';
import { MESSAGES, forMembers } from '../../site/members';
import { Messages } from './Messages';

export const metadata: Metadata = { title: 'Messages · Inside Escala' };

// For the people inside. Anyone else finds what is here, and the door.
export default async function MessagesPage({ searchParams }: { searchParams: Promise<{ c?: string }> }) {
  return forMembers('/messages', MESSAGES, (me) => me.messages, async () => {
    const [listing, { c }] = await Promise.all([readMessages(), searchParams]);
    return <Messages arrived={listing} first={typeof c === 'string' ? c : null} />;
  }, true);
}
