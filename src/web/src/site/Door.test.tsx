// The door as someone meets it. The server and the people are made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Mine } from '../membership';
import { Door } from './Door';

const refresh = vi.fn();
vi.mock('next/navigation', () => ({ useRouter: () => ({ refresh }) }));

let sent: Array<{ path: string; body: unknown }>;
let answers: Record<string, number>;

beforeEach(() => {
  sent = [];
  answers = {};
  refresh.mockClear();
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push({ path, body: init?.body ? JSON.parse(String(init.body)) : undefined });
    return new Response(null, { status: answers[path] ?? 204 });
  });
});
afterEach(cleanup);

const user = userEvent.setup();
const none: Mine = { state: 'none' };
const door = (mine: Mine) => render(<Door mine={mine} path="/messages" title="Come on in." />);
const enter = async (code: string): Promise<void> => {
  await user.clear(screen.getByLabelText('Invitation link or code'));
  await user.type(screen.getByLabelText('Invitation link or code'), code);
  await user.click(screen.getByRole('button', { name: 'Continue' }));
};

test('someone not signed in signs in or makes an account, and hears that it takes an invitation', () => {
  render(<Door mine={null} path="/rooms/r1" title="Come on in." />);
  expect(screen.getByRole('heading', { name: 'Come on in.' })).toBeTruthy();
  expect(screen.getByRole('link', { name: 'Sign in' }).getAttribute('href')).toBe('/signin?return=%2Frooms%2Fr1');
  expect(screen.getByRole('link', { name: 'Create an account' }).getAttribute('href')).toBe('/join?to=%2Frooms%2Fr1');
  expect(document.body.textContent).toMatch(/by invitation, from one neighbor to another\. *Sign in *Have an invitation\?/);
  expect(document.body.textContent).not.toMatch(/code|member/i);
});

test('someone with an account and no invitation is asked for it', () => {
  door(none);
  expect(screen.getByRole('heading', { name: 'Finish signing up.' })).toBeTruthy();
  expect(screen.getAllByRole('button').map((button) => button.textContent)).toEqual(['Continue']);
  expect(document.body.textContent).not.toMatch(/member|BuildingLink|front desk/i);
});

test('a wrong code says so and the right one goes on', async () => {
  door(none);
  answers['/api/membership/invitation'] = 400;
  await enter('wrong123');
  expect(await screen.findByText('That invitation code didn’t match. Check it and try again.')).toBeTruthy();
  expect(refresh).not.toHaveBeenCalled();

  answers = {};
  await enter('k7mp 4tq9');
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent.at(-1)).toEqual({ path: '/api/membership/invitation', body: { code: 'K7MP4TQ9' } });
});

test('a code that was sent before invitations were the only way in still works', async () => {
  door({ state: 'code', way: 'desk' });
  answers['/api/membership/invitation'] = 400;
  await enter('k7mp 4tq9');
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent.map((s) => s.path)).toEqual(['/api/membership/invitation', '/api/membership/code']);
});

test('someone with no such code is not asked a second time', async () => {
  door(none);
  answers['/api/membership/invitation'] = 400;
  await enter('wrong123');
  await screen.findByText('That invitation code didn’t match. Check it and try again.');
  expect(sent.map((s) => s.path)).toEqual(['/api/membership/invitation']);
});

test('the whole link does as well as the code', async () => {
  door(none);
  await enter('https://insideescala.example/join/K7MP4TQ9');
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent).toEqual([{ path: '/api/membership/invitation', body: { code: 'K7MP4TQ9' } }]);
});
