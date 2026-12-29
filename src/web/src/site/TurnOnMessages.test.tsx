// Turning Messages on, the first time someone goes there. The server and the people are made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { TurnOnMessages } from './TurnOnMessages';

const refresh = vi.hoisted(() => vi.fn());
vi.mock('next/navigation', () => ({ useRouter: () => ({ refresh }) }));

const ada = { id: 'a1', name: 'Ada Example', unit: '', email: 'ada@example.com', phone: '', about: '', signedInWith: 'ada@example.com' };
let sent: Array<{ path: string; body: unknown }>;
let failing: string;
beforeEach(() => {
  sent = [];
  failing = '';
  refresh.mockClear();
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push({ path, body: JSON.parse(String(init?.body)) });
    return new Response(null, { status: path === failing ? 500 : 204 });
  });
});
afterEach(cleanup);
const user = userEvent.setup();

test('it says what turning it on means, keeps who they are, then turns it on and draws the page', async () => {
  render(<TurnOnMessages arrived={ada} />);
  expect(screen.getByText(/other members can find you by name/)).toBeTruthy();
  await user.type(screen.getByLabelText('Unit (optional)'), '1204');
  await user.click(screen.getByRole('button', { name: 'Turn on Messages' }));
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent).toEqual([
    { path: '/api/membership/profile', body: { name: 'Ada Example', unit: '1204', email: 'ada@example.com', phone: '', about: '' } },
    { path: '/api/membership/messages', body: { on: true } },
  ]);
});

test('not now goes home and changes nothing', () => {
  render(<TurnOnMessages arrived={ada} />);
  expect(screen.getByRole('link', { name: 'Not now' }).getAttribute('href')).toBe('/');
  expect(sent).toEqual([]);
});

test.each(['/api/membership/profile', '/api/membership/messages'])('a name is needed, and a failure at %s says so and keeps what was typed', async (path) => {
  render(<TurnOnMessages arrived={ada} />);
  await user.clear(screen.getByLabelText('Name'));
  expect((screen.getByRole('button', { name: 'Turn on Messages' }) as HTMLButtonElement).disabled).toBe(true);
  failing = path;
  await user.type(screen.getByLabelText('Name'), 'Ada');
  await user.click(screen.getByRole('button', { name: 'Turn on Messages' }));
  expect(await screen.findByRole('alert')).toBeTruthy();
  expect(sent.at(-1)!.path).toBe(path);
  expect((screen.getByLabelText('Name') as HTMLInputElement).value).toBe('Ada');
  expect(refresh).not.toHaveBeenCalled();
});
