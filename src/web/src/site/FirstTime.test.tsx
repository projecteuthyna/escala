// The last step in. The server and the people are made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { FirstTime } from './FirstTime';

const refresh = vi.hoisted(() => vi.fn());
vi.mock('next/navigation', () => ({ useRouter: () => ({ refresh }) }));

const ada = { id: 'a1', name: 'Ada Example', unit: '', email: 'ada@example.com', phone: '', about: '', signedInWith: 'ada@example.com' };
let kept: unknown[];
let status: number;
beforeEach(() => {
  kept = [];
  status = 204;
  refresh.mockClear();
  vi.stubGlobal('fetch', async (_: string, init?: RequestInit) => {
    kept.push(JSON.parse(String(init?.body)));
    return new Response(null, { status });
  });
});
afterEach(cleanup);
const user = userEvent.setup();

test('a name and a unit are kept with what was there, and the page is drawn again', async () => {
  render(<FirstTime arrived={ada} />);
  await user.type(screen.getByLabelText('Unit'), '1204');
  await user.click(screen.getByRole('button', { name: 'Continue' }));
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(kept).toEqual([{ name: 'Ada Example', unit: '1204', email: 'ada@example.com', phone: '', about: '' }]);
});

test('a name is needed, and a failure says so and keeps what was typed', async () => {
  render(<FirstTime arrived={ada} />);
  await user.clear(screen.getByLabelText('Name'));
  expect((screen.getByRole('button', { name: 'Continue' }) as HTMLButtonElement).disabled).toBe(true);
  status = 500;
  await user.type(screen.getByLabelText('Name'), 'Ada');
  await user.click(screen.getByRole('button', { name: 'Continue' }));
  expect(await screen.findByRole('alert')).toBeTruthy();
  expect((screen.getByLabelText('Name') as HTMLInputElement).value).toBe('Ada');
  expect(refresh).not.toHaveBeenCalled();
});
