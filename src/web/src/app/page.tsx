// The home page: a question, the rooms, the suggestion box, something good to know, and what is coming up.

import { comingUp } from '../meetings';
import { listMeetings, listRooms, readGoodToKnow, readQuestion, whoIsHere } from '../server/api';
import { Page } from '../site/Page';
import { Home } from './Home';

export default async function HomePage() {
  const [me, list, question, rooms, know] = await Promise.all([whoIsHere(), listMeetings(), readQuestion(), listRooms(), readGoodToKnow()]);
  const now = new Date();
  return (
    <Page me={me}>
      <Home who={me ? (me.member ? 'member' : 'unfinished') : 'out'} question={question} rooms={rooms} know={know} soon={comingUp(list, now)} now={now} />
    </Page>
  );
}
