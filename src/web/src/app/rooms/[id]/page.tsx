import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { readRoom } from '../../../server/api';
import { MESSAGES, forMembers } from '../../../site/members';
import { Room } from './Room';

export const metadata: Metadata = { title: 'Room · Inside Escala' };

// A room's page: what it is for, and who is in it for the people who are.
export default async function RoomProfilePage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return forMembers(`/rooms/${encodeURIComponent(id)}`, MESSAGES, (me) => me.messages, async (me) => {
    const room = await readRoom(id);
    if (!room) notFound();
    return <Room arrived={room} me={me.id ?? ''} />;
  });
}
