// The home page: a question, the rooms, the suggestion box, and what is coming up.

import { comingUp } from '../meetings';
import { listMeetings, listRooms, readQuestion, whoIsHere } from '../server/api';
import { Page } from '../site/Page';
import { Home } from './Home';

export default async function HomePage() {
  const [me, list, question, rooms] = await Promise.all([whoIsHere(), listMeetings(), readQuestion(), listRooms()]);
  const now = new Date();
  return (
    <Page me={me}>
      <Home who={me ? (me.member ? 'member' : 'unfinished') : 'out'} question={question} rooms={rooms} soon={comingUp(list, now)} now={now} />
    </Page>
  );
}
