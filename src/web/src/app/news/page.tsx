import type { Metadata } from 'next';
import { Band, Opening, Page as Front } from '../../../design/components/index.js';
import { todayOf } from '../../meetings';
import { NEWS_HREF } from '../../news';
import { listNews, readMembership, whoIsHere } from '../../server/api';
import { ComingSoon } from '../../site/ComingSoon';
import { Door } from '../../site/Door';
import { Page } from '../../site/Page';
import { Stories } from './Stories';

export const metadata: Metadata = { title: 'News · Inside Escala' };

// The building's news, the newest first, for members. Anyone else finds the door.
export default async function NewsPage() {
  const [me, stories] = await Promise.all([whoIsHere(), listNews()]);
  if (!stories) {
    const mine = me ? await readMembership() : null;
    const door = !me || (mine && mine.state !== 'member') ? <Door mine={mine} path={NEWS_HREF} title="News is for neighbors.">Read what management sends out, on any screen.</Door> : null;
    return (
      <Page me={me} asks>
        <Band title="News" />
        <Front className="front" aside={door} opening={<Opening title="Know what’s going on in the building.">The newsletter, and notices from management.</Opening>}>
          {door ? null : <p className="arc-note" role="status">News didn’t open just now. Try again in a minute.</p>}
        </Front>
      </Page>
    );
  }
  if (stories.length === 0) {
    return (
      <ComingSoon name="News" title="The building’s news is coming here." ask="What would you like to see in News?">
        <p>Notices from management will appear here, along with reports on what’s before the Board, news from the committees, and events in the building.</p>
      </ComingSoon>
    );
  }
  const today = todayOf(new Date());
  return (
    <Page me={me} asks>
      <Band title="News" />
      <main className="news"><Stories stories={stories} today={today} /></main>
    </Page>
  );
}
