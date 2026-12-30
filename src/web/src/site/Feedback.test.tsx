// Asking what people would like to see, as someone answers. The server is made up.
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { Feedback, FeedbackLine } from './Feedback';

vi.mock('next/navigation', () => ({ usePathname: () => '/governance/how-it-works' }));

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
const LINE = 'What else would you like to see here?';

test('the line opens the box in place, ready to write in, and closes it again', async () => {
  render(<FeedbackLine />);
  expect(screen.queryByRole('textbox')).toBeNull();
  await user.click(screen.getByRole('button', { name: LINE }));
  expect(document.activeElement).toBe(screen.getByRole('textbox', { name: LINE }));
  await user.click(screen.getByRole('button', { name: LINE }));
  expect(screen.queryByRole('textbox')).toBeNull();
});

test('a note goes with the page it was written on, and the box says it is in', async () => {
  render(<FeedbackLine />);
  await user.click(screen.getByRole('button', { name: LINE }));
  await user.type(screen.getByRole('textbox'), 'A picture of the Board.');
  await user.click(screen.getByRole('button', { name: 'Send' }));
  expect(sent).toEqual([{ path: '/api/notes', body: { note: 'A picture of the Board.', page: '/governance/how-it-works' } }]);
  expect(screen.getByRole('status').textContent).toBe('Your note is in.');
});

test('where there is nothing to read yet the box is open under its own question, and a note that did not go in stays', async () => {
  answer = 429;
  render(<Feedback ask="Which kites?" />);
  expect(screen.getByRole('heading', { name: 'Which kites?' })).toBeTruthy();
  const box = screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'Which kites?' });
  await user.type(box, 'All of them.');
  await user.click(screen.getByRole('button', { name: 'Send' }));
  expect(screen.getByRole('alert').textContent).toContain('Try again tomorrow');
  expect(box.value).toBe('All of them.');
});
