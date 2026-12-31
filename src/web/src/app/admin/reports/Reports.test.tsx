// Settling the messages people reported. The people and what they said are made up.
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import type { Reported } from '../../../admin';
import { Reports } from './Reports';

afterEach(cleanup);

const report: Reported = { message: 7, text: 'Something unkind.', at: '2030-01-30T20:00:00Z', by: 'id', byName: 'Ada Example', room: 'Dog owners', reportedBy: ['Grace Example'], reportedAt: '2030-01-30T21:00:00Z' };

test('a reported message can be left as it is, and is then not waiting', async () => {
  const fetched = vi.fn(async () => new Response(null, { status: 204 }));
  vi.stubGlobal('fetch', fetched);
  render(<Reports arrived={[report]} />);
  expect(screen.getByText('Something unkind.')).toBeTruthy();
  fireEvent.click(screen.getByRole('button', { name: 'Leave it' }));
  await waitFor(() => expect(screen.getByText('No reports are waiting.')).toBeTruthy());
  expect(fetched).toHaveBeenCalledWith('/api/admin/reports/7/keep', expect.anything());
});

test('one that couldn’t be settled stays, and the page says so', async () => {
  vi.stubGlobal('fetch', async () => new Response(null, { status: 500 }));
  render(<Reports arrived={[report]} />);
  fireEvent.click(screen.getByRole('button', { name: 'Leave it' }));
  expect(await screen.findByRole('alert')).toBeTruthy();
  expect(screen.getByText('Something unkind.')).toBeTruthy();
});
