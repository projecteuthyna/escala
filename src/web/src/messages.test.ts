// How a conversation is laid out to be read. The people are made up.
import { expect, test } from 'vitest';
import { type Said, initials, joinedText, layOut, tileMark } from './messages';

const now = new Date(2026, 5, 10, 18, 0);
const at = (day: number, hour: number, minute = 0): string => new Date(2026, 5, day, hour, minute).toISOString();
let next = 0;
const said = (byName: string, text: string, when: string, mine = false): Said => ({ id: ++next, kind: 'said', by: byName, byName, mine, text, at: when });
const joined = (byName: string, when: string, invitedBy?: string): Said => ({ id: ++next, kind: 'joined', by: byName, byName, mine: false, text: '', at: when, invitedBy });

test('a room’s tile carries its number, or else its first letter', () => {
  expect(tileMark('Floor 24')).toBe('24');
  expect(tileMark('Dog owners')).toBe('D');
  expect(tileMark('24 hour gym')).toBe('24');
  expect(tileMark('Class of 2019')).toBe('C');
});

test('initials are the first and last names’ first letters', () => {
  expect(initials('Ada Example')).toBe('AE');
  expect(initials('grace')).toBe('G');
  expect(initials('Garage & EV charging')).toBe('GC');
  expect(initials('  ')).toBe('?');
});

test('people who joined are told in one line', () => {
  expect(joinedText(['Ada'])).toBe('Ada joined');
  expect(joinedText(['Ada', 'Grace'])).toBe('Ada and Grace joined');
  expect(joinedText(['Ada', 'Grace', 'Linus'])).toBe('Ada and 2 others joined');
  expect(joinedText(['Ada'], 'Grace')).toBe('Ada joined, invited by Grace');
});

test('what one person says in a run is gathered, and a pause or another voice starts again', () => {
  const laid = layOut([
    said('Ada', 'One.', at(10, 9, 0)), said('Ada', 'Two.', at(10, 9, 2)), said('Ada', 'Later.', at(10, 9, 30)),
    said('Grace', 'Me.', at(10, 9, 31), true),
  ], null, now);

  expect(laid.map((l) => l.kind)).toEqual(['day', 'group', 'group', 'group']);
  expect(laid[0]).toMatchObject({ label: 'Today' });
  expect(laid[1]).toMatchObject({ byName: 'Ada', said: [{ text: 'One.' }, { text: 'Two.' }] });
  expect(laid[3]).toMatchObject({ mine: true });
});

test('each day is marked, and what is new is marked once, at someone else’s first new message', () => {
  const first = said('Ada', 'Old.', at(9, 20));
  const laid = layOut([first, said('Me', 'Mine.', at(10, 8), true), said('Ada', 'New.', at(10, 9)), said('Ada', 'Newer.', at(10, 9, 1))], first.id, now);

  expect(laid.map((l) => (l.kind === 'day' ? l.label : l.kind))).toEqual(['Yesterday', 'group', 'Today', 'group', 'new', 'group']);
  expect(laid[5]).toMatchObject({ said: [{ text: 'New.' }, { text: 'Newer.' }] });
});

test('people joining one after another share a line; an invitation has its own', () => {
  const laid = layOut([joined('Ada', at(10, 9)), joined('Grace', at(10, 10)), joined('Linus', at(10, 11)), joined('Tom', at(10, 12), 'Ada'), said('Ada', 'Welcome.', at(10, 13))], null, now);

  expect(laid.filter((l) => l.kind === 'joined').map((l) => l.kind === 'joined' && l.text)).toEqual(['Ada and 2 others joined', 'Tom joined, invited by Ada']);
});
