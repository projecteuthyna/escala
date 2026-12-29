// The rules the admin pages go by. The people are made up.
import { expect, test } from 'vitest';
import { type Account, type Job, type Membership, type Person, found, jobSays, nameOf, outOfStep, standingOf, thirtyDays, topOf } from './admin';

const account = (more: Partial<Account> = {}): Account => ({ id: 'a', name: 'Ada Example', email: 'ada@example.com', signsInWith: 'email', enabled: true, admin: false, createdAt: '2030-01-01T00:00:00Z', ...more });
const membership = (more: Partial<Membership> = {}): Membership => ({ id: 'a', name: 'Ada E', email: 'ada@example.com', state: 'member', way: 'added', unit: '1204', askedAt: '2030-01-02T00:00:00Z', note: '', invitation: '', invitedBy: '', messages: false, ...more });

test('a member goes by their name here, and anyone else by their account’s', () => {
  expect(nameOf({ id: 'a', account: account(), membership: membership() })).toBe('Ada E');
  expect(nameOf({ id: 'a', account: account(), membership: membership({ state: 'closed' }) })).toBe('Ada Example');
  expect(nameOf({ id: 'a', account: account({ name: '' }) })).toBe('ada@example.com');
});

test('the two records are said to be out of step only when both could be read', () => {
  const left: Person = { id: 'a', membership: membership() };
  expect(outOfStep(left, 'ok')).toMatch(/no account in Entra/);
  expect(outOfStep(left, 'refused')).toBeNull();
  expect(outOfStep({ id: 'a', account: account({ enabled: false }), membership: membership() }, 'ok')).toMatch(/turned off/);
  expect(outOfStep({ id: 'a', account: account(), membership: membership() }, 'ok')).toBeNull();
});

test('people are found by any part of their name, email or unit, the newest first', () => {
  const ada: Person = { id: 'a', account: account(), membership: membership() };
  const grace: Person = { id: 'g', account: account({ id: 'g', name: 'Grace Example', email: 'grace@example.com', createdAt: '2030-02-01T00:00:00Z' }) };
  const asking: Person = { id: 'b', membership: membership({ id: 'b', state: 'asking', name: 'Bea' }) };
  const all = [ada, grace, asking];
  expect(found(all, '', 'all').map((p) => p.id)).toEqual(['g', 'b', 'a']);
  expect(found(all, 'ada 1204', 'all').map((p) => p.id)).toEqual(['b', 'a']);
  expect(found(all, '', 'none').map((p) => p.id)).toEqual(['g']);
  expect(all.map(standingOf)).toEqual(['member', 'none', 'waiting']);
});

test('a job is late after three turns without a run that worked', () => {
  const now = new Date('2030-01-01T12:00:00Z');
  const job = (more: Partial<Job>): Job => ({ name: 'j', everyMinutes: 10, failure: '', ...more });
  const says = (more: Partial<Job>, since = '2030-01-01T00:00:00Z'): string => jobSays(job(more), now, since).health;
  expect(says({ startedAt: '2030-01-01T11:50:00Z', finishedAt: '2030-01-01T11:50:01Z', succeededAt: '2030-01-01T11:50:01Z' })).toBe('good');
  expect(says({ startedAt: '2030-01-01T11:00:00Z', finishedAt: '2030-01-01T11:00:01Z', succeededAt: '2030-01-01T11:00:01Z' })).toBe('bad');
  expect(says({ startedAt: '2030-01-01T11:55:00Z' })).toBe('good');
  expect(says({ startedAt: '2030-01-01T11:00:00Z' })).toBe('bad');
  expect(says({ startedAt: '2030-01-01T11:59:00Z', finishedAt: '2030-01-01T11:59:01Z', failure: 'No.' })).toBe('bad');
  expect(says({}, '2030-01-01T11:59:00Z')).toBe('waiting');
  expect(says({})).toBe('bad');
});

test('there are thirty days up to today, with nothing on the ones nothing was counted for', () => {
  const days = thirtyDays([{ day: '2030-03-01', signedIn: 3, notSignedIn: 1 }], '2030-03-02');
  expect(days).toHaveLength(30);
  expect([days[0]!.day, days[28], days[29]!.day]).toEqual(['2030-02-01', { day: '2030-03-01', signedIn: 3, notSignedIn: 1 }, '2030-03-02']);
  expect([0, 3, 7, 41, 175, 1000].map(topOf)).toEqual([4, 4, 10, 50, 200, 1000]);
});
