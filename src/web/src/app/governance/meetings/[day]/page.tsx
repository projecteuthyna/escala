import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { dayOf } from '../../../../meetings';
import { whoIsHere } from '../../../../server/api';
import { BoardMeeting, theMeetings } from '../../BoardMeeting';

type Props = { params: Promise<{ day: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { day } = await params;
  return { title: `Board meeting${/^\d{4}-\d\d-\d\d$/.test(day) ? `, ${dayOf(day)}` : ''} · Inside Escala` };
}

// One Board meeting, for everyone; what is in it is for members.
export default async function MeetingPage({ params }: Props) {
  const { day } = await params;
  const [me, { list, now }] = await Promise.all([whoIsHere(), theMeetings()]);
  const meeting = list.find((each) => each.date === day);
  if (!meeting) notFound();
  return <BoardMeeting meeting={meeting} list={list} me={me} now={now} />;
}
