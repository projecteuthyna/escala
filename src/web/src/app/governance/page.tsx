import type { Metadata } from 'next';
import { redirect } from 'next/navigation';
import { HOW_HREF } from '../../governance';
import { nextOf } from '../../meetings';
import { whoIsHere } from '../../server/api';
import { BoardMeeting, theMeetings } from './BoardMeeting';

export const metadata: Metadata = { title: 'Governance · Inside Escala' };

// For everyone, signed in or not. It opens on the next meeting there is.
export default async function GovernancePage() {
  const [me, { list, now }] = await Promise.all([whoIsHere(), theMeetings()]);
  const meeting = nextOf(list, now);
  if (!meeting) redirect(HOW_HREF);
  return <BoardMeeting meeting={meeting} list={list} me={me} now={now} />;
}
