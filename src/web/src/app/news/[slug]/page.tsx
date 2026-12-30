import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { Band, Opening, Page as Front, Pill, Pills } from '../../../../design/components/index.js';
import { IconChevronLeft } from '../../../../design/components/Icons.jsx';
import { todayOf } from '../../../meetings';
import { NEWS_HREF, storyHref } from '../../../news';
import { readMembership, readStory, whoIsHere } from '../../../server/api';
import { Door } from '../../../site/Door';
import { Page } from '../../../site/Page';
import { StoryPage } from '../StoryPage';

type Props = { params: Promise<{ slug: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const story = await readStory((await params).slug);
  return { title: `${story ? story.headline.replace(/\.$/, '') : 'News'} · Inside Escala` };
}

// One story, for members. Anyone else finds the door, whether or not there is a story here.
export default async function OneStory({ params }: Props) {
  const { slug } = await params;
  const [me, story] = await Promise.all([whoIsHere(), readStory(slug)]);
  if (story) {
    return (
      <Page me={me} asks>
        <Band title="News"><Pills label="News"><Pill icon={<IconChevronLeft />} href={NEWS_HREF}>All news</Pill></Pills></Band>
        <StoryPage story={story} today={todayOf(new Date())} />
      </Page>
    );
  }
  if (me?.member) notFound();
  const mine = me ? await readMembership() : null;
  const door = !me || (mine && mine.state !== 'member') ? <Door mine={mine} path={storyHref(slug)} title="News is for neighbors.">Come in to read this.</Door> : null;
  return (
    <Page me={me}>
      <Band title="News" />
      <Front className="front" aside={door} opening={<Opening title="Know what’s going on in the building.">The newsletter, and notices from management.</Opening>}>
        {door ? null : <p className="arc-note" role="status">This didn’t open just now. Try again in a minute.</p>}
      </Front>
    </Page>
  );
}
