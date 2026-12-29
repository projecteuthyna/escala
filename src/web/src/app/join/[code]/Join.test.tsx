// Following an invitation's link, once signed in. The server is made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { Join } from './Join';

const router = { replace: vi.fn() };
vi.mock('next/navigation', () => ({ useRouter: () => router }));

let sent: unknown[];
let status: number;
beforeEach(() => {
  sent = [];
  status = 204;
  router.replace.mockClear();
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push([path, JSON.parse(String(init?.body))]);
    return new Response(null, { status });
  });
});
afterEach(cleanup);

test.each([204, 409])('the code is entered once and leads to the page they came for (%i)', async (answer) => {
  status = answer;
  render(<Join code="K7MP4TQ9" to="/rooms/r1" />);
  await waitFor(() => expect(router.replace).toHaveBeenCalledWith('/rooms/r1'));
  expect(sent).toEqual([['/api/membership/invitation', { code: 'K7MP4TQ9' }]]);
});

test('a code that can’t be used anymore is said to be, and not offered another try', async () => {
  status = 410;
  render(<Join code="K7MP4TQ9" to="/rooms/r1" />);
  expect(await screen.findByText('That invitation can’t be used anymore.')).toBeTruthy();
  expect(screen.queryByRole('button')).toBeNull();
  expect(router.replace).not.toHaveBeenCalled();
});

test('a failure can be tried again', async () => {
  status = 500;
  render(<Join code="K7MP4TQ9" to="/rooms/r1" />);
  const again = await screen.findByRole('button', { name: 'Try again' });
  status = 204;
  await userEvent.setup().click(again);
  await waitFor(() => expect(router.replace).toHaveBeenCalledWith('/rooms/r1'));
});
