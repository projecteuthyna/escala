// The door as someone meets it: one sentence, and a code to enter. The server
// and the people are made up.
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
const none: Mine = { state: 'none', welcomed: false };
const door = (mine: Mine) => render(<Door mine={mine} feature="Messages" />);
const enter = async (code: string): Promise<void> => {
  await user.clear(screen.getByLabelText('Invitation code'));
  await user.type(screen.getByLabelText('Invitation code'), code);
  await user.click(screen.getByRole('button', { name: 'Continue' }));
};

test('the door says what is needed, and nothing about where a code comes from', () => {
  door(none);
  expect(screen.getByRole('heading', { name: 'You need an Inside Escala invitation code to use Messages.' })).toBeTruthy();
  expect(screen.getAllByRole('button').map((button) => button.textContent)).toEqual(['Continue']);
  expect(document.body.textContent).not.toMatch(/member|BuildingLink|front desk/i);
});

test('a wrong code says so and the right one goes on', async () => {
  door(none);
  answers['/api/membership/invitation'] = 400;
  await enter('wrong123');
  expect(await screen.findByText('That code didn’t match. Check it and try again.')).toBeTruthy();
  expect(refresh).not.toHaveBeenCalled();

  answers = {};
  await enter('k7mp 4tq9');
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent.at(-1)).toEqual({ path: '/api/membership/invitation', body: { code: 'k7mp 4tq9' } });
});

test('a code that was sent before invitations were the only way in still works', async () => {
  door({ state: 'code', way: 'desk', welcomed: false });
  answers['/api/membership/invitation'] = 400;
  await enter('k7mp 4tq9');
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent.map((s) => s.path)).toEqual(['/api/membership/invitation', '/api/membership/code']);
});

test('someone with no such code is not asked a second time', async () => {
  door(none);
  answers['/api/membership/invitation'] = 400;
  await enter('wrong123');
  await screen.findByText('That code didn’t match. Check it and try again.');
  expect(sent.map((s) => s.path)).toEqual(['/api/membership/invitation']);
});
