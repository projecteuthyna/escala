// The page for a sign-in that didn't finish. Who is here is made up.
import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import UnfinishedPage from './page';

const here = vi.hoisted(() => ({ me: null as object | null }));
vi.mock('../../server/api', () => ({ whoIsHere: async () => here.me }));
vi.mock('next/navigation', () => ({
  redirect: (to: string) => { throw new Error(`redirected to ${to}`); },
  usePathname: () => '/sign-in-unfinished',
}));

beforeEach(() => { here.me = null; });
afterEach(cleanup);
const open = (asked: { return?: string; create?: string }) => UnfinishedPage({ searchParams: Promise.resolve(asked) });

test.each([
  [{ return: '/results' }, '/signin?return=%2Fresults'],
  [{ return: '/join/K7MP4TQ9', create: '1' }, '/signin?return=%2Fjoin%2FK7MP4TQ9&create=1'],
  [{ return: '//elsewhere.example' }, '/signin?return=%2F'],
  [{}, '/signin?return=%2F'],
])('trying again begins the same sign-in (%o)', async (asked, again) => {
  render(await open(asked));
  expect(screen.getByRole('heading', { name: 'Sign-in didn’t finish.' })).toBeTruthy();
  expect(screen.getByRole('link', { name: 'Try again' }).getAttribute('href')).toBe(again);
});

test('someone who is signed in after all goes on to the page they came for', async () => {
  here.me = { name: 'Ada Example' };
  await expect(open({ return: '/results' })).rejects.toThrow('redirected to /results');
});
