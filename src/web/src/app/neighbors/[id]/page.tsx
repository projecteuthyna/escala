import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { readNeighbor } from '../../../server/api';
import { MESSAGES, forMembers } from '../../../site/members';
import { Neighbor } from './Neighbor';

export const metadata: Metadata = { title: 'Neighbor · Inside Escala' };

// A neighbor's profile: their name, and whatever else they chose to show.
export default async function NeighborPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return forMembers(`/neighbors/${encodeURIComponent(id)}`, MESSAGES, (me) => me.messages, async () => {
    const card = await readNeighbor(id);
    if (!card) notFound();
    return <Neighbor arrived={card} />;
  });
}
