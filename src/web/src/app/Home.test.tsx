// The home page as someone uses it. The server and the dates are made up.
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Listed } from '../meetings';
import type { GoodToKnow, HomeQuestion } from '../api';
import { Home, type Who } from './Home';

let sent: unknown[];
let answer: number;
let reply: unknown;
beforeEach(() => {
  sent = [];
  answer = 204;
  reply = null;
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push({ path, body: JSON.parse(String(init?.body)) });
    return new Response(reply ? JSON.stringify(reply) : null, { status: answer });
  });
});
afterEach(cleanup);

const user = userEvent.setup();
const now = new Date('2030-03-01T20:00:00Z');
const date = (day: string): Listed => ({ date: day, kind: 'board', time: '17:00', agenda: false, zoom: false, minutes: false });

const asked: HomeQuestion = {
  slug: 'pets', ask: 'How many pets do you have?', taken: false, shownAt: 25,
  options: [{ id: 'no-pets', label: 'None' }, { id: 'one', label: 'One' }],
};
const fact: GoodToKnow = { title: 'Kites are allowed on the roof.', body: 'Bring your own string.' };
const home = (more: { who?: Who; question?: HomeQuestion | null; know?: GoodToKnow | null; soon?: Listed[] } = {}) => (
  <Home who="out" question={asked} rooms={[{ id: 'r1', name: 'Pets', purpose: 'Any kind', in: false }]} know={fact} soon={[]} now={now} {...more} />
);

test('what is good to know is shown as it is kept, and left out when there is nothing', () => {
  const { rerender } = render(home());
  expect(screen.getByRole('heading', { name: 'Good to know' })).toBeTruthy();
  expect(screen.getByText('Kites are allowed on the roof.')).toBeTruthy();
  expect(screen.getByText('Bring your own string.')).toBeTruthy();

  rerender(home({ know: null }));
  expect(screen.queryByRole('heading', { name: 'Good to know' })).toBeNull();
});

test('an answer is sent with one press, and someone already in is offered nothing more', async () => {
  answer = 200;
  reply = { ...asked, taken: true };
  render(home({ who: 'member' }));
  await user.click(screen.getByRole('button', { name: 'None' }));

  expect(sent).toEqual([{ path: '/api/question/pets', body: { pick: 'no-pets' } }]);
  expect(screen.getByText('Your answer is in.')).toBeTruthy();
  expect(screen.getByText('We’ll show everyone’s at 25 answers.')).toBeTruthy();
  expect(screen.queryByRole('link', { name: 'Create an account' })).toBeNull();
});

test('the counts are shown when there are enough', async () => {
  answer = 200;
  reply = { ...asked, taken: true, counts: [{ key: 'no-pets', count: 20 }, { key: 'one', count: 7 }] };
  render(home());
  await user.click(screen.getByRole('button', { name: 'One' }));

  expect(screen.getByText('Here’s how we answered.')).toBeTruthy();
  expect(screen.getByText('20')).toBeTruthy();
  expect(screen.getByRole('link', { name: 'Sign in' }).getAttribute('href')).toBe('/signin?return=%2F');
});

test('an answer that did not go in can be given again', async () => {
  answer = 500;
  render(home());
  await user.click(screen.getByRole('button', { name: 'One' }));
  expect(screen.getByRole('alert').textContent).toContain('didn’t go through');
  expect(screen.getByRole('button', { name: 'One' })).toBeTruthy();
});

test('only a member is asked who else should be here', () => {
  const { rerender } = render(home({ who: 'member' }));
  expect(screen.getByRole('link', { name: 'Invite a neighbor' }).getAttribute('href')).toBe('/invite');
  for (const who of ['out', 'unfinished'] as const) {
    rerender(home({ who }));
    expect(screen.queryByRole('link', { name: 'Invite a neighbor' })).toBeNull();
  }
});

test('someone who answers without an account hears that it takes an invitation', () => {
  render(home({ question: { ...asked, taken: true } }));
  expect(screen.getByText('Inside Escala is by invitation, from one neighbor to another.')).toBeTruthy();
  expect(screen.getByRole('link', { name: 'Create an account' }).getAttribute('href')).toBe('/join');
});

test('a room leads to its page, and with no question the suggestion box is on the cover', () => {
  render(home({ question: null }));
  expect(screen.getByRole('link', { name: /Pets/ }).getAttribute('href')).toBe('/rooms/r1');
  expect(screen.getByRole('link', { name: /Start a room/ }).getAttribute('href')).toBe('/messages?new=room');
  expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('What would make living at Escala better?');
  expect(screen.getAllByRole('textbox')).toHaveLength(1);
});

test('a note is sent, and the box says it is in', async () => {
  render(home());
  expect(screen.getByRole('status').textContent).toBe('We don’t keep your name with your note. To stay anonymous, leave out your name and unit.');
  const box = screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'What would make living at Escala better?' });
  await user.type(box, 'More benches.');
  await user.click(screen.getByRole('button', { name: 'Send' }));

  expect(sent).toEqual([{ path: '/api/notes', body: { note: 'More benches.' } }]);
  expect(screen.getByRole('status').textContent).toBe('Your note is in.');
  expect(box.value).toBe('');
});

test('a note that did not go in stays in the box', async () => {
  answer = 500;
  render(home());
  await user.type(screen.getByRole('textbox'), 'More benches.');
  await user.click(screen.getByRole('button', { name: 'Send' }));

  expect(screen.getByRole('alert').textContent).toContain('didn’t go through');
  expect(screen.getByRole<HTMLTextAreaElement>('textbox').value).toBe('More benches.');
});

test('each date coming up leads to its page, and with none there is no heading', () => {
  const { unmount } = render(home({ soon: [date('2030-03-05')] }));
  expect(screen.getByRole('link', { name: /Mar 5 Board meeting 5:00 PM/ }).getAttribute('href')).toBe('/governance/meetings/2030-03-05');
  unmount();
  render(home());
  expect(screen.queryByText('Coming up')).toBeNull();
});
