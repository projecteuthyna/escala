import { expect, test } from 'vitest';
import { type Dated, byAddress, dayIn, daysOn, detailOf, namesOf, openOn, outOn, partId, partsToList, sorted, whenOf } from './news';

// Made-up things with dates, read on one made-up day.
const today = '2031-05-06';
const at = (on: string, rest: Partial<Dated> = {}): Dated => ({ on, title: 'Kites', ...rest });

test('what is to come is soonest first, and what is over is latest first', () => {
  const dates = [at('2031-05-20'), at('2031-05-01'), at('2031-05-06'), at('2031-05-03'), at('2031-04-01', { until: '2031-05-06' })];
  const { coming, over } = sorted(dates, today);
  expect(coming.map((each) => each.on)).toEqual(['2031-04-01', '2031-05-06', '2031-05-20']);
  expect(over.map((each) => each.on)).toEqual(['2031-05-03', '2031-05-01']);
});

test('a date says when it is, for the day it is read', () => {
  expect(detailOf(at('2031-05-06', { time: '5 PM' }), today)).toBe('Today, 5 PM');
  expect(detailOf(at('2031-05-07', { time: '3 to 5 PM', place: 'The Attic', note: 'exclusive' }), today)).toBe('Tomorrow, 3 to 5 PM, The Attic, exclusive');
  expect(detailOf(at('2031-06-01'), today)).toBe('');
  expect(whenOf(at('2031-05-01', { until: '2031-05-26' }), today)).toBe('Until May 26');
  expect(whenOf(at('2031-05-10', { until: '2032-01-02' }), today)).toBe('May 10 to January 2, 2032');
  expect(whenOf(at('2031-05-25', { time: '5:15 PM' }), today)).toBe('May 25, 5:15 PM');
  expect(whenOf(at('2031-04-01', { until: '2031-05-05', time: 'Daily' }), today)).toBe('Ended May 5');
});

test('a story says the day it came out, with the year once that is over', () => {
  expect([outOn(today, today), outOn('2031-05-05', today), dayIn('2030-12-18', today)]).toEqual(['Today', 'May 5', 'December 18, 2030']);
  expect(daysOn('2031-12-31', 1)).toBe('2032-01-01');
});

test('a schedule opens on today, or on the nearest day it has', () => {
  const days = ['2031-05-04', '2031-05-06', '2031-05-08'].map((on) => ({ on, names: ['Ada'] }));
  expect([openOn(days, today), openOn(days, '2031-05-07'), openOn(days, '2031-01-01'), openOn(days, '2032-01-01')]).toEqual(['2031-05-06', '2031-05-08', '2031-05-04', '2031-05-08']);
  expect([namesOf(['Ada']), namesOf(['Ada', 'Grace']), namesOf(['Ada', 'Grace', 'Linus'])]).toEqual(['Ada', 'Ada and Grace', 'Ada, Grace and Linus']);
});

test('only a story with many parts lists them', () => {
  expect(partsToList(['One', 'Two', 'Three'])).toEqual([]);
  expect(partsToList(['One', 'Two', 'Three', 'Four'])).toHaveLength(4);
  expect([partId('Stairs & such'), partId('!')]).toEqual(['stairs-such', 'part']);
});

test('an email address in a paragraph stands apart, without the full stop after it', () => {
  expect(byAddress('Write to ada.l@kites.example.com.')).toEqual(['Write to ', 'ada.l@kites.example.com', '.']);
  expect(byAddress('Kites @ 5 PM')).toEqual(['Kites @ 5 PM']);
});
