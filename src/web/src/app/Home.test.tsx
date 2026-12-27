// The home page as someone uses it. The server and the dates are made up.
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Listed } from '../meetings';
import { Home } from './Home';

let sent: unknown[];
let answer: number;
beforeEach(() => {
  sent = [];
  answer = 204;
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push({ path, body: JSON.parse(String(init?.body)) });
    return new Response(null, { status: answer });
  });
});
afterEach(cleanup);

const user = userEvent.setup();
const now = new Date('2030-03-01T20:00:00Z');
const date = (day: string): Listed => ({ date: day, kind: 'board', time: '17:00', agenda: false, zoom: false, minutes: false });

test('a note is sent, and the box says it is in', async () => {
  render(<Home soon={[]} now={now} />);
  expect(screen.getByRole('status').textContent).toBe('Notes are anonymous.');
  const box = screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'What would make living at Escala better?' });
  await user.type(box, 'More benches.');
  await user.click(screen.getByRole('button', { name: 'Send' }));

  expect(sent).toEqual([{ path: '/api/notes', body: { note: 'More benches.' } }]);
  expect(screen.getByRole('status').textContent).toBe('Your note is in.');
  expect(box.value).toBe('');
});

test('a note that did not go in stays in the box', async () => {
  answer = 500;
  render(<Home soon={[]} now={now} />);
  await user.type(screen.getByRole('textbox'), 'More benches.');
  await user.click(screen.getByRole('button', { name: 'Send' }));

  expect(screen.getByRole('alert').textContent).toContain('didn’t go through');
  expect(screen.getByRole<HTMLTextAreaElement>('textbox').value).toBe('More benches.');
});

test('each date coming up leads to its page, and with none there is no heading', () => {
  const { unmount } = render(<Home soon={[date('2030-03-05')]} now={now} />);
  expect(screen.getByRole('link', { name: /Mar 5 Board meeting 5:00 PM/ }).getAttribute('href')).toBe('/governance/meetings/2030-03-05');
  unmount();
  render(<Home soon={[]} now={now} />);
  expect(screen.queryByText('Coming up')).toBeNull();
});
