import { expect, test } from 'vitest';
import { type Listed, hourOf, lineOf, nextOf, onTheRow, stageOf, weekdayOf } from './meetings';

// Made-up meetings, two weeks apart, at five in Seattle.
const at = (date: string, rest: Partial<Listed> = {}): Listed => ({ date, time: '17:00', agenda: false, zoom: false, minutes: false, ...rest });
const list = [at('2031-01-07', { minutes: true }), at('2031-01-21'), at('2031-02-04'), at('2031-02-18')];

test('a meeting is today by Seattle\u2019s clock, and over three hours after it starts', () => {
  const meeting = at('2031-01-21');
  expect(stageOf(meeting, new Date('2031-01-21T07:59:00Z'))).toBe('before'); // 11:59 PM the night before
  expect(stageOf(meeting, new Date('2031-01-21T08:00:00Z'))).toBe('today');
  expect(stageOf(meeting, new Date('2031-01-22T03:59:00Z'))).toBe('today'); // 7:59 PM
  expect(stageOf(meeting, new Date('2031-01-22T04:00:00Z'))).toBe('over');
  // In summer the clock is an hour on.
  expect(stageOf(at('2031-07-15'), new Date('2031-07-16T03:00:00Z'))).toBe('over');
});

test('Governance opens on the next meeting, or the last there was', () => {
  expect(nextOf(list, new Date('2031-01-25T20:00:00Z'))?.date).toBe('2031-02-04');
  expect(nextOf(list, new Date('2031-06-01T20:00:00Z'))?.date).toBe('2031-02-18');
  expect(nextOf([], new Date())).toBeUndefined();
});

test('the row has the last meeting, the ones to come, and the one that is open', () => {
  const now = new Date('2031-01-25T20:00:00Z');
  expect(onTheRow(list, now).map((each) => each.date)).toEqual(['2031-01-21', '2031-02-04', '2031-02-18']);
  expect(onTheRow(list, now, '2031-01-07')).toHaveLength(4);
});

test('a card says where its meeting stands', () => {
  const now = new Date('2031-01-21T20:00:00Z');
  expect(list.map((each) => lineOf(each, now))).toEqual(['The minutes are in', 'Today, 5:00 PM', '5:00 PM', '5:00 PM']);
  expect(lineOf(at('2031-01-14'), now)).toBe('Minutes to come');
  expect([hourOf('09:05'), hourOf('12:00'), hourOf('00:30')]).toEqual(['9:05 AM', '12:00 PM', '12:30 AM']);
  expect(weekdayOf('2031-01-21')).toBe('Tuesday');
});
