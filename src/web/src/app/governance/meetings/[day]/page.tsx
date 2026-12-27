import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { dayOf, nameOf } from '../../../../meetings';
import { listMeetings, whoIsHere } from '../../../../server/api';
import { OneDate, theMeetings } from '../../OneDate';

type Props = { params: Promise<{ day: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { day } = await params;
  const meeting = (await listMeetings()).find((each) => each.date === day);
  return { title: `${meeting ? `${nameOf(meeting.kind)}, ${dayOf(day)}` : 'Governance'} · Inside Escala` };
}

// A Board meeting, the annual meeting, or the day nominations close, for everyone; what is in it is for members.
export default async function MeetingPage({ params }: Props) {
  const { day } = await params;
  const [me, { list, now }] = await Promise.all([whoIsHere(), theMeetings()]);
  const meeting = list.find((each) => each.date === day);
  if (!meeting) notFound();
  return <OneDate meeting={meeting} list={list} me={me} now={now} />;
}
