// What the overview says of signing in. The server and its counts are made up.
import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import type { SignIns, Site } from '../../admin';
import { Overview } from './Overview';

afterEach(cleanup);

const site: Site = { version: '1', runningSince: '2030-01-01T00:00:00Z', checks: [{ name: 'database', state: 'ok', ms: 1 }], jobs: [] };
const show = (signIns: SignIns): void => {
  vi.stubGlobal('fetch', async () => Response.json({ state: 'ok', traffic: { days: [], failures: [], signIns } }));
  render(<Overview site={site} now="2030-01-31T20:00:00Z" />);
};

test('sign-ins that didn’t finish are counted, and a few are nothing wrong', async () => {
  show({ finished: 7, unfinished: 2, lastUnfinishedAt: '2030-01-30T20:00:00Z', finishedLately: 0, unfinishedLately: 2 });
  expect(await screen.findByText(/7 sign-ins finished in 30 days, and 2 didn’t\. The last that didn’t was/)).toBeTruthy();
  expect(screen.getByText('The site is working.')).toBeTruthy();
});

test('it says so when nobody gets in', async () => {
  show({ finished: 7, unfinished: 3, lastUnfinishedAt: '2030-01-31T19:00:00Z', finishedLately: 0, unfinishedLately: 3 });
  expect(await screen.findByText('Something needs a look.')).toBeTruthy();
  expect(screen.getByText(/Signing in: 3 didn’t finish in the last day, and none did/)).toBeTruthy();
});

test('a link that brought in many people in a day is pointed out', async () => {
  vi.stubGlobal('fetch', async () => Response.json({ state: 'down' }));
  render(<Overview site={{ ...site, busyLinks: [{ by: 'Ada Example', joined: 14 }] }} now="2030-01-31T20:00:00Z" />);
  expect(screen.getByText('Something needs a look.')).toBeTruthy();
  expect(screen.getByRole('link', { name: /14 people joined with Ada Example’s invitation in a day/ }).getAttribute('href')).toBe('/admin/invitations');
});

test('one that got in is enough', async () => {
  show({ finished: 8, unfinished: 5, lastUnfinishedAt: '2030-01-31T19:00:00Z', finishedLately: 1, unfinishedLately: 5 });
  expect(await screen.findByText(/8 sign-ins finished/)).toBeTruthy();
  expect(screen.getByText('The site is working.')).toBeTruthy();
});

test('unread mail is waiting, by address, and a mailbox with none is not', () => {
  vi.stubGlobal('fetch', async () => Response.json({ state: 'down' }));
  render(<Overview now="2030-01-31T20:00:00Z" site={{ ...site, mailboxes: [
    { address: 'one@example.com', state: 'ok', unread: 1 }, { address: 'three@example.com', state: 'ok', unread: 3 }, { address: 'none@example.com', state: 'ok', unread: 0 },
  ] }} />);
  expect(screen.getByRole('link', { name: /^1 unread message ?one@example\.com/ }).getAttribute('href')).toBe('https://outlook.office.com/mail/one@example.com/');
  expect(screen.getByRole('link', { name: /^3 unread messages ?three@example\.com/ })).toBeTruthy();
  expect(screen.queryByRole('link', { name: /none@example\.com/ })).toBeNull();
  expect(screen.getByText('The site is working.')).toBeTruthy();
});

test('a mailbox that can’t be read is something wrong, not nothing unread', () => {
  vi.stubGlobal('fetch', async () => Response.json({ state: 'down' }));
  render(<Overview now="2030-01-31T20:00:00Z" site={{ ...site, mailboxes: [{ address: 'one@example.com', state: 'ok', unread: 0 }, { address: 'two@example.com', state: 'refused' }] }} />);
  expect(screen.getByText('Something needs a look.')).toBeTruthy();
  expect(screen.getByText('Mail to two@example.com: not allowed')).toBeTruthy();
  expect(screen.getByText('Not allowed')).toBeTruthy();
});
