// The home page: the suggestion box, and what is coming up.

import { comingUp } from '../meetings';
import { listMeetings, whoIsHere } from '../server/api';
import { Page } from '../site/Page';
import { Home } from './Home';

export default async function HomePage() {
  const [me, list] = await Promise.all([whoIsHere(), listMeetings()]);
  const now = new Date();
  return (
    <Page me={me}>
      <Home soon={comingUp(list, now)} now={now} />
    </Page>
  );
}
