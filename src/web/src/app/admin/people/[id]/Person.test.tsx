// A person's page as an admin uses it. The server and the people are made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Account, Membership } from '../../../../admin';
import { PersonView } from './Person';

const refresh = vi.fn();
vi.mock('next/navigation', () => ({ useRouter: () => ({ refresh, push: vi.fn() }) }));

let sent: string[];
let status: number;
beforeEach(() => {
  sent = [];
  status = 204;
  refresh.mockClear();
  // jsdom has a dialog and no way to open one.
  HTMLDialogElement.prototype.showModal = function open() { this.open = true; };
  HTMLDialogElement.prototype.close = function close() { this.open = false; };
  vi.stubGlobal('fetch', async (path: string) => {
    sent.push(path);
    return new Response(null, { status });
  });
});
afterEach(cleanup);

const user = userEvent.setup();
const account: Account = { id: 'a1', name: 'Ada Example', email: 'ada@example.com', signsInWith: 'google', enabled: true, admin: false };
const membership: Membership = { id: 'a1', name: 'Ada E', email: 'ada@example.com', state: 'member', way: 'invitation', unit: '', askedAt: '2030-01-02T00:00:00Z', memberAt: '2030-01-02T00:00:00Z', note: '', invitation: 'ABCD2345', invitedBy: 'Grace Example', messages: true };
/** The button that opens a question, and the one in it, have the same words. */
const press = async (name: string): Promise<void> => {
  await user.click(screen.getAllByRole('button', { name })[0]!);
  await user.click(screen.getAllByRole('button', { name }).at(-1)!);
};

test('an account that isn’t a member is made one, once that is meant', async () => {
  render(<PersonView person={{ id: 'a1', account }} directory="ok" />);
  expect(screen.getByText('Not a member')).toBeTruthy();
  await user.click(screen.getByRole('button', { name: 'Make a member' }));
  expect(sent).toEqual([]);
  await user.click(screen.getAllByRole('button', { name: 'Make a member' }).at(-1)!);
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent).toEqual(['/api/admin/people/a1/add']);
});

test('a membership is ended, and the page says who let them in', async () => {
  render(<PersonView person={{ id: 'a1', account, membership }} directory="ok" />);
  expect(screen.getByText('Invitation ABCD 2345, from Grace Example')).toBeTruthy();
  await press('End membership');
  await waitFor(() => expect(sent).toEqual(['/api/membership/kept/a1/end']));
});

test('a change that didn’t go through says so', async () => {
  status = 503;
  render(<PersonView person={{ id: 'a1', account }} directory="ok" />);
  await press('Make a member');
  expect((await screen.findByRole('alert')).textContent).toMatch(/didn’t go through/);
  expect(refresh).not.toHaveBeenCalled();
});

test('with no account to read there is nobody to make a member of', () => {
  render(<PersonView person={{ id: 'a1', membership: { ...membership, state: 'closed', note: 'declined' } }} directory="refused" />);
  expect(screen.queryByRole('button', { name: 'Make a member' })).toBeNull();
  expect(screen.getByText(/isn’t allowed to read the accounts/)).toBeTruthy();
});

test('the page says whether Messages is on, and leads to what neighbors see only when they can see it', () => {
  const { rerender } = render(<PersonView person={{ id: 'a1', account, membership }} directory="ok" />);
  expect(screen.getByRole('link', { name: 'See what neighbors see' })).toBeTruthy();
  rerender(<PersonView person={{ id: 'a1', account, membership: { ...membership, messages: false } }} directory="ok" />);
  expect(screen.getByText('Off, so neighbors can’t find them')).toBeTruthy();
  expect(screen.queryByRole('link', { name: 'See what neighbors see' })).toBeNull();
});
