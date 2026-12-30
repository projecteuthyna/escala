'use client';

// The stories in the list, and which of them came out since this person last
// had it open. Having it open is what the service is told, so those are told
// apart here, for as long as the visit lasts: coming back from a story, what
// was new still is.

import Link from 'next/link';
import { useEffect, useState } from 'react';
import { send } from '../../api';
import { type Listed, outOn, partId, partsToList, sourceOf, storyHref } from '../../news';
import { StoryGlyph } from './StoryGlyph';

const KEPT = 'news-new';
/** How long after the list was last open it is still the same visit. */
const VISIT = 30 * 60_000;

/** What was new earlier in this visit, or nothing where the browser keeps none of it. */
function earlier(): string[] {
  try {
    const { at, slugs } = JSON.parse(sessionStorage.getItem(KEPT) ?? '{}') as { at?: number; slugs?: string[] };
    return at && Date.now() - at < VISIT && Array.isArray(slugs) ? slugs : [];
  } catch {
    return [];
  }
}

function Item({ story, fresh, today }: { story: Listed; fresh: boolean; today: string }) {
  const href = storyHref(story.slug);
  const parts = partsToList(story.parts);
  return (
    <li className="news-item">
      <span className="news-glyph"><StoryGlyph name={story.glyph} /></span>
      <div>
        <p className="news-when">{fresh ? <b>New</b> : null}{[story.draft ? 'Draft' : null, outOn(story.day, today), sourceOf(story.source)].filter(Boolean).join(' · ')}</p>
        <h2><Link prefetch={false} href={href}>{story.headline}</Link></h2>
        {story.line ? <p className="news-say">{story.line}</p> : null}
        {parts.length > 0
          ? <p className="news-parts">{parts.map((title) => <Link key={title} prefetch={false} href={`${href}#${partId(title)}`}>{title}</Link>)}</p>
          : story.letter ? <p className="news-go"><Link prefetch={false} href={href} aria-label={`Read the letter: ${story.headline}`}>Read the letter</Link></p> : null}
      </div>
    </li>
  );
}

export function Stories({ stories, today }: { stories: Listed[]; today: string }) {
  const [before, setBefore] = useState<readonly string[]>([]);
  useEffect(() => {
    const kept = earlier();
    setBefore(kept);
    try {
      sessionStorage.setItem(KEPT, JSON.stringify({ at: Date.now(), slugs: [...new Set([...kept, ...stories.filter((each) => each.new).map((each) => each.slug)])] }));
    } catch {
      // Then coming back from a story, it is no longer marked.
    }
    void send('/api/news/opened');
  }, [stories]);
  return <ul className="news-in">{stories.map((story) => <Item key={story.slug} story={story} fresh={story.new || before.includes(story.slug)} today={today} />)}</ul>;
}
