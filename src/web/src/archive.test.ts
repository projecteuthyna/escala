// The archive's lists. The documents are made up.
import { expect, test } from 'vitest';
import { type Paper, fullDay, meetingsIn, paperHref, papersOf, shortDay, yearsOf } from './archive';

const paper = (date: string, kind: Paper['kind'], title: string): Paper => ({ id: `${date}-${kind}-${title.toLowerCase()}`, title, date, kind });
const papers = [paper('2031-12-08', 'board', 'Agenda'), paper('2031-12-08', 'budget', 'Slides'), paper('2031-05-06', 'special', 'Agenda'), paper('2031-05-06', 'special', 'Minutes'), paper('2030-02-01', 'annual', 'Minutes')];

test('the years come newest first, each once', () => {
  expect(yearsOf(papers)).toEqual(['2031', '2030']);
  expect(yearsOf([])).toEqual([]);
});

test('a year has its meetings, and two on one day stay apart', () => {
  expect(meetingsIn(papers, '2031').map((each) => [each.date, each.kind, each.papers.map((one) => one.title)])).toEqual([
    ['2031-12-08', 'board', ['Agenda']], ['2031-12-08', 'budget', ['Slides']], ['2031-05-06', 'special', ['Agenda', 'Minutes']],
  ]);
  expect(meetingsIn(papers, '2029')).toEqual([]);
});

test('a document opens at its page, and from the start on the first', () => {
  expect(paperHref('2031-05-06-special-minutes', 3)).toBe('/api/governance/archive/files/2031-05-06-special-minutes#page=3');
  expect(paperHref('kites', 1)).toBe('/api/governance/archive/files/kites');
  expect(paperHref('kites')).toBe('/api/governance/archive/files/kites');
});

test('a meeting’s page has that meeting’s documents and no other’s', () => {
  expect(papersOf(papers, '2031-12-08', 'board').map((each) => each.title)).toEqual(['Agenda']);
  expect(papersOf(papers, '2031-05-06', 'board')).toHaveLength(2);
  expect(papersOf(papers, '2030-02-01', 'annual')).toHaveLength(1);
  expect(papersOf(papers, '2030-02-01', 'nominations')).toEqual([]);
});

test('days read as people write them', () => {
  expect([fullDay('2031-05-06'), shortDay('2031-05-06')]).toEqual(['May 6, 2031', 'May 6']);
});
