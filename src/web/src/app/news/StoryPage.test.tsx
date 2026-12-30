// A story as a member reads it. The stories are made up.
import { cleanup, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, test } from 'vitest';
import type { Story } from '../../news';
import { StoryPage } from './StoryPage';

afterEach(cleanup);

const today = '2031-05-06';
const story = (rest: Partial<Story>): Story => ({ slug: 'kites', day: '2031-05-04', source: 'management', headline: 'Fly a kite.', pieces: [], documents: [], draft: false, ...rest });

const newsletter = story({
  headline: 'The kite newsletter',
  documents: ['The newsletter as it was sent'],
  pieces: [
    { kind: 'text', title: 'Hello', words: ['Write to us.'], contacts: [{ name: 'Ada', email: 'ada@example.com' }] },
    { kind: 'dates', title: 'Rooms', dates: [{ on: '2031-05-07', title: 'The Attic', time: 'Noon' }, { on: '2031-05-01', title: 'The Cellar' }] },
    { kind: 'dates', title: 'In the city', dates: [{ on: '2031-04-01', until: '2031-05-05', title: 'A kite show' }, { on: '2031-05-09', title: 'A kite race' }] },
    { kind: 'schedule', title: 'At the desk', days: [{ on: '2031-05-06', names: ['Ada', 'Grace'] }, { on: '2031-05-07', names: ['Linus'] }] },
    { kind: 'contacts', title: 'Call us', contacts: [{ name: 'The desk', phone: '206.555.0100' }] },
  ],
});

test('a newsletter lists its parts, and leads to the document it came as', () => {
  render(<StoryPage story={newsletter} today={today} />);
  const parts = within(screen.getByRole('navigation', { name: 'In this story' })).getAllByRole('link');
  expect(parts.map((each) => each.getAttribute('href'))).toEqual(['#hello', '#rooms', '#in-the-city', '#at-the-desk']);
  for (const each of parts) expect(document.querySelector(each.getAttribute('href')!)).toBeTruthy();
  expect(screen.getByRole('link', { name: /as it was sent/ }).getAttribute('href')).toBe('/api/news/kites/documents/0');
  expect(screen.getByRole('link', { name: 'ada@example.com' }).getAttribute('href')).toBe('mailto:ada@example.com');
  expect(screen.getByRole('link', { name: '206.555.0100' }).getAttribute('href')).toBe('tel:2065550100');
});

test('what is over is out of the way', () => {
  render(<StoryPage story={newsletter} today={today} />);
  expect(screen.getByText('Tomorrow, Noon')).toBeTruthy();
  expect(screen.getByText('The Cellar').closest('details')?.open).toBe(false);
  expect(screen.getByText('Ended May 5')).toBeTruthy();
  expect(within(document.querySelector<HTMLElement>('#in-the-city')!).getAllByRole('listitem').map((each) => each.querySelector('b')?.textContent)).toEqual(['A kite race', 'A kite show']);
  cleanup();
  // With nothing to come, there is nothing to fold it behind.
  render(<StoryPage story={newsletter} today="2031-08-01" />);
  expect(screen.getByText('The Cellar').closest('details')).toBeNull();
});

test('the schedule opens on today, and another day can be picked', async () => {
  render(<StoryPage story={newsletter} today={today} />);
  expect(screen.getByRole('status').textContent).toBe('Today, Tuesday, May 6Ada and Grace');
  await userEvent.setup().click(screen.getByRole('button', { name: 'Wednesday, May 7' }));
  expect(screen.getByRole('status').textContent).toBe('Wednesday, May 7Linus');
});

test('a letter is whole, with our headline outside it, and a draft says it is one', () => {
  render(<StoryPage today={today} story={story({ draft: true, line: 'From the roof.', pieces: [{ kind: 'letter', words: ['Dear neighbors,', 'Kites are here.'], signed: ['Sincerely,', 'Ada'] }] })} />);
  const letter = screen.getByRole('article', { name: 'The letter' });
  expect(letter.textContent).toBe('EscalaDear neighbors,Kites are here.Sincerely,Ada');
  expect(screen.queryByRole('navigation')).toBeNull();
  expect(screen.getByText(/Only admins can see it/)).toBeTruthy();
});

test('a letter has its headings, and an email address in it can be pressed', () => {
  render(<StoryPage today={today} story={story({ pieces: [{ kind: 'letter', words: ['Dear neighbors,', 'How to enter', 'Write to ada@example.com.'], headings: ['How to enter'] }] })} />);
  const letter = within(screen.getByRole('article', { name: 'The letter' }));
  expect(letter.getAllByRole('heading').map((each) => each.textContent)).toEqual(['How to enter']);
  expect(letter.getByRole('link', { name: 'ada@example.com' }).getAttribute('href')).toBe('mailto:ada@example.com');
  expect(letter.getByText(/^Write to/).textContent).toBe('Write to ada@example.com.');
});
