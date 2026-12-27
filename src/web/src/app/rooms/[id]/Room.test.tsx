// A room's page, for its owner, for someone in it and for someone who is not.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { RoomPage } from '../../../messages';
import { Room } from './Room';

const pushed = vi.hoisted(() => vi.fn());
vi.mock('next/navigation', () => ({ useRouter: () => ({ push: pushed, refresh: () => {} }) }));

const room: RoomPage = {
  id: 'r1', name: 'Dog owners', purpose: 'Walks and sitters', open: true, count: 2, standing: false, role: 'owner',
  people: [{ id: 'a1', name: 'Ada Example', role: 'owner' }, { id: 'g1', name: 'Grace Example', role: 'member' }],
};
let sent: Array<{ path: string; body: unknown }>;
beforeEach(() => {
  sent = [];
  pushed.mockClear();
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    if (init?.method === 'POST') sent.push({ path, body: init.body ? JSON.parse(String(init.body)) : undefined });
    return new Response(null, { status: 204 });
  });
});
afterEach(cleanup);
const user = userEvent.setup();

test('its owner changes its name and what it is for in place', async () => {
  render(<Room arrived={room} me="a1" />);
  await user.click(screen.getByRole('button', { name: 'More' }));
  await user.click(screen.getByText('Edit room'));
  await user.clear(screen.getByLabelText('Name'));
  await user.type(screen.getByLabelText('Name'), 'Dogs of Escala');
  await user.click(screen.getByRole('button', { name: 'Save' }));

  expect(await screen.findByRole('heading', { name: 'Dogs of Escala' })).toBeTruthy();
  expect(sent).toEqual([{ path: '/api/messages/rooms/r1', body: { name: 'Dogs of Escala', purpose: 'Walks and sitters' } }]);
});

test('someone in it may not edit it, and leaving asks first', async () => {
  render(<Room arrived={{ ...room, role: 'member' }} me="g1" />);
  await user.click(screen.getByRole('button', { name: 'More' }));
  expect(screen.queryByText('Edit room')).toBeNull();
  await user.click(screen.getByText('Leave room'));
  expect(sent).toEqual([]);
  await user.click(screen.getByRole('button', { name: 'Leave' }));
  await waitFor(() => expect(pushed).toHaveBeenCalledWith('/messages'));
  expect(sent[0]?.path).toBe('/api/messages/conversations/r1/leave');
});

test('someone not in it sees how many are, and joins', async () => {
  render(<Room arrived={{ ...room, role: '', people: [] }} me="l1" />);
  expect(screen.getByText('2 people')).toBeTruthy();
  expect(screen.queryByRole('button', { name: 'Message' })).toBeNull();
  await user.click(screen.getByRole('button', { name: 'Join' }));
  await waitFor(() => expect(pushed).toHaveBeenCalledWith('/messages?c=r1'));
});
