// One's own profile: read as neighbors see it, and changed in place.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { ProfileForm } from './ProfileForm';

vi.mock('next/navigation', () => ({ useRouter: () => ({ refresh: () => {} }) }));

const ada = { id: 'a1', name: 'Ada Example', unit: '1204', email: '', phone: '', about: '', signedInWith: 'ada@example.com' };
let kept: unknown[];
let status: number;
beforeEach(() => {
  kept = [];
  status = 204;
  vi.stubGlobal('fetch', async (_: string, init?: RequestInit) => {
    kept.push(JSON.parse(String(init?.body)));
    return new Response(null, { status });
  });
});
afterEach(cleanup);
const user = userEvent.setup();

test('what is missing can be added where it would show, and is kept', async () => {
  render(<ProfileForm arrived={ada} messages />);
  expect(screen.getByRole('heading', { name: 'Ada Example' })).toBeTruthy();
  expect(screen.getByText('Unit 1204')).toBeTruthy();

  await user.click(screen.getByRole('button', { name: 'Add a phone number' }));
  expect(document.activeElement).toBe(screen.getByLabelText('Phone'));
  await user.keyboard('206 555 0142');
  await user.click(screen.getByRole('button', { name: 'Save' }));

  expect(await screen.findByText('206 555 0142')).toBeTruthy();
  expect(kept).toEqual([{ name: 'Ada Example', unit: '1204', email: '', phone: '206 555 0142', about: '' }]);
  expect(screen.getByRole('button', { name: 'Edit profile' })).toBeTruthy();
});

test('Cancel puts back what was there, and a failure keeps what was typed', async () => {
  render(<ProfileForm arrived={ada} messages />);
  await user.click(screen.getByRole('button', { name: 'Edit profile' }));
  await user.type(screen.getByLabelText('Name'), ' Lovelace');
  await user.click(screen.getByRole('button', { name: 'Cancel' }));
  expect(screen.getByRole('heading', { name: 'Ada Example' })).toBeTruthy();
  expect(kept).toEqual([]);

  status = 500;
  await user.click(screen.getByRole('button', { name: 'Edit profile' }));
  await user.type(screen.getByLabelText('Name'), ' Lovelace');
  await user.click(screen.getByRole('button', { name: 'Save' }));
  expect(await screen.findByRole('alert')).toBeTruthy();
  expect((screen.getByLabelText('Name') as HTMLInputElement).value).toBe('Ada Example Lovelace');
});

test('Messages is turned off and on where it says what that means, and stays put when it didn’t go through', async () => {
  render(<ProfileForm arrived={ada} messages />);
  const messages = screen.getByRole('switch', { name: 'Messages' }) as HTMLInputElement;
  expect(messages.checked).toBe(true);
  await user.click(messages);
  expect(await screen.findByText(/Neighbors can’t find you/)).toBeTruthy();
  expect([messages.checked, kept]).toEqual([false, [{ on: false }]]);

  status = 500;
  await user.click(messages);
  expect(await screen.findByRole('alert')).toBeTruthy();
  expect(messages.checked).toBe(false);

  status = 204;
  await user.click(messages);
  await waitFor(() => expect(messages.checked).toBe(true));
  expect(screen.queryByRole('alert')).toBeNull();
});
