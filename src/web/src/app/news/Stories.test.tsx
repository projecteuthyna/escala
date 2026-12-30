// The list of stories, and the dot on News. The stories are made up.
import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Listed } from '../../news';
import { Frame } from '../../site/Frame';
import { Stories } from './Stories';

let path = '/news';
vi.mock('next/navigation', () => ({ usePathname: () => path }));

const me = { name: 'Ada Example', email: 'ada@example.com', admin: false, messages: false, member: true, news: true };
const story = (slug: string, fresh: boolean): Listed => ({ slug, day: '2031-05-04', source: 'management', glyph: 'mail', headline: slug, parts: [], letter: true, new: fresh, draft: false });
const asked: string[] = [];

beforeEach(() => {
  asked.length = 0;
  sessionStorage.clear();
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    asked.push(`${init?.method ?? 'GET'} ${url}`);
    return new Response(url === '/api/me' ? JSON.stringify(me) : null, { status: url === '/api/me' ? 200 : 204 });
  }));
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

const marked = (): string[] => screen.getAllByRole('listitem').filter((each) => each.querySelector('b')?.textContent === 'New').map((each) => each.querySelector('h2')!.textContent!);

test('what is new is marked, and stays so for the visit', () => {
  render(<Stories stories={[story('kites', true), story('string', false)]} today="2031-05-06" />);
  expect(marked()).toEqual(['kites']);
  expect(asked).toEqual(['POST /api/news/opened']);
  cleanup();
  // Back from a story, when the service has it as opened.
  render(<Stories stories={[story('tails', true), story('kites', false), story('string', false)]} today="2031-05-06" />);
  expect(marked()).toEqual(['tails', 'kites']);
  cleanup();
  vi.useFakeTimers({ now: Date.now() + 31 * 60_000 });
  render(<Stories stories={[story('tails', false), story('kites', false)]} today="2031-05-06" />);
  expect(marked()).toEqual([]);
});

test('News has a dot when there is something new, but not for someone looking at the list', () => {
  path = '/governance';
  const { rerender } = render(<Frame me={me}>The page</Frame>);
  expect(screen.getByRole('img', { name: 'new stories' }).textContent).toBe('');
  path = '/news';
  rerender(<Frame me={me}>The page</Frame>);
  expect(screen.queryByRole('img', { name: 'new stories' })).toBeNull();
  path = '/governance';
  rerender(<Frame me={{ ...me, news: false }}>The page</Frame>);
  expect(screen.queryByRole('img', { name: 'new stories' })).toBeNull();
});
