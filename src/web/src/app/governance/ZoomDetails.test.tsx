// Putting in how to join a meeting on Zoom. The server and the details are made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { ZoomDetails } from './ZoomDetails';

const refresh = vi.hoisted(() => vi.fn());
vi.mock('next/navigation', () => ({ useRouter: () => ({ refresh }) }));

let sent: Array<[path: string, body: unknown]>;
let status: number;
beforeEach(() => {
  sent = [];
  status = 204;
  refresh.mockClear();
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push([path, JSON.parse(String(init?.body))]);
    return new Response(null, { status });
  });
});
afterEach(cleanup);
const user = userEvent.setup();

test('details are kept for the meeting, and for the later ones when asked', async () => {
  render(<ZoomDetails date="2031-05-06" zoom={null} />);
  await user.click(screen.getByRole('button', { name: 'Add the Zoom details' }));
  expect((screen.getByRole('button', { name: 'Save' }) as HTMLButtonElement).disabled).toBe(true);
  await user.type(screen.getByLabelText('Zoom link'), 'https://example.zoom.us/j/1');
  await user.type(screen.getByLabelText('Meeting ID'), '000 0000 0000');
  await user.click(screen.getByLabelText('The same for every later meeting'));
  await user.click(screen.getByRole('button', { name: 'Save' }));
  await waitFor(() => expect(refresh).toHaveBeenCalled());
  expect(sent).toEqual([['/api/governance/meetings/2031-05-06/zoom', { link: 'https://example.zoom.us/j/1', number: '000 0000 0000', passcode: '', phone: '', later: true }]]);
  expect(screen.getByRole('button', { name: 'Add the Zoom details' })).toBeTruthy();
});

test('a link that is not Zoom\u2019s says so and keeps what was typed', async () => {
  status = 400;
  render(<ZoomDetails date="2031-05-06" zoom={{ link: 'https://example.zoom.us/j/1', number: '', passcode: '', phone: '' }} />);
  await user.click(screen.getByRole('button', { name: 'Change the Zoom details' }));
  await user.type(screen.getByLabelText('Passcode'), 'made-up');
  await user.click(screen.getByRole('button', { name: 'Save' }));
  expect((await screen.findByRole('alert')).textContent).toMatch(/isn’t a Zoom link/);
  expect((screen.getByLabelText('Passcode') as HTMLInputElement).value).toBe('made-up');
  expect(refresh).not.toHaveBeenCalled();
});
