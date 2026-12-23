// Becoming a member as someone does it: choosing a way, saying who they are,
// and entering a code. The server and the people are made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Mine } from '../membership';
import { Join } from './Join';

const refresh = vi.fn();
vi.mock('next/navigation', () => ({ useRouter: () => ({ refresh }) }));

let sent: Array<{ path: string; body: unknown }>;
let answer: number;

beforeEach(() => {
  sent = [];
  answer = 204;
  refresh.mockClear();
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push({ path, body: init?.body ? JSON.parse(String(init.body)) : undefined });
    return new Response(null, { status: answer });
  });
});
afterEach(cleanup);

const user = userEvent.setup();
const none: Mine = { state: 'none', welcomed: false };
const join = (mine: Mine) => render(<Join mine={mine} feature="Messages are" email="ada@example.com" />);

test('someone who is not a member chooses a way and says who they are', async () => {
  join(none);
  expect(screen.getByText('Messages are for people who live or own at Escala. How would you like to confirm that?')).toBeTruthy();

  await user.click(screen.getByRole('button', { name: /Get a code at the front desk/ }));
  expect(screen.getByText('We’ll leave an envelope for you at the front desk. Who should we address it to?')).toBeTruthy();
  await user.type(screen.getByLabelText('Your name and unit number'), 'Ada Example, 1204');
  await user.click(screen.getByRole('button', { name: 'Send request' }));

  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent).toEqual([{ path: '/api/membership/ask', body: { way: 'desk', wrote: 'Ada Example, 1204' } }]);
});

test('choosing email asks who to look for, and Back returns to the two ways', async () => {
  join(none);
  await user.click(screen.getByRole('button', { name: /Confirm by email/ }));
  expect(screen.getByText(/We’ll look you up on BuildingLink/)).toBeTruthy();

  await user.click(screen.getByRole('button', { name: 'Back' }));
  expect(screen.getByRole('heading', { name: 'Become a member' })).toBeTruthy();
});

test('a request that is in says what was asked, and can be started over', async () => {
  join({ state: 'asking', way: 'email', welcomed: false });
  expect(screen.getByText('You asked to confirm by email. Watch the email you share on BuildingLink for next steps.')).toBeTruthy();

  await user.click(screen.getByRole('button', { name: 'Start over' }));
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent[0]?.path).toBe('/api/membership/start-over');
});

test('a wrong code says so and the right one goes on', async () => {
  join({ state: 'code', way: 'desk', expiresOn: '2027-01-22', welcomed: false });
  expect(screen.getByText('We left an envelope for you at the front desk. The code is inside.')).toBeTruthy();
  expect(screen.getByText(/The code expires January 22\./)).toBeTruthy();

  answer = 400;
  await user.type(screen.getByLabelText('Code'), 'wrong123');
  await user.click(screen.getByRole('button', { name: 'Continue' }));
  expect(await screen.findByText('That code didn’t match. Check it and try again.')).toBeTruthy();
  expect(refresh).not.toHaveBeenCalled();

  answer = 204;
  await user.clear(screen.getByLabelText('Code'));
  await user.type(screen.getByLabelText('Code'), 'k7mp 4tq9');
  await user.click(screen.getByRole('button', { name: 'Continue' }));
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent.at(-1)).toEqual({ path: '/api/membership/code', body: { code: 'k7mp 4tq9' } });
});

test('a request that was sent back says why, over the two ways', () => {
  join({ state: 'none', note: 'no-email', welcomed: false });
  expect(screen.getByText(/We couldn’t find an email for you on BuildingLink/)).toBeTruthy();
});
