import type { Metadata } from 'next';
import { readMessages } from '../../server/api';
import { MESSAGES, forMembers } from '../../site/members';
import { Messages } from './Messages';

export const metadata: Metadata = { title: 'Messages · Inside Escala' };

// For the people inside. Anyone else finds what is here, and the door.
export default async function MessagesPage({ searchParams }: { searchParams: Promise<{ c?: string; new?: string }> }) {
  const start = (await searchParams).new === 'room';
  return forMembers(start ? '/messages?new=room' : '/messages', MESSAGES, (me) => me.messages, async () => {
    const [listing, { c }] = await Promise.all([readMessages(), searchParams]);
    return <Messages arrived={listing} first={typeof c === 'string' ? c : null} start={start} />;
  }, true);
}
