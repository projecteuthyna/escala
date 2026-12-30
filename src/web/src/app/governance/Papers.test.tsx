// @vitest-environment jsdom
// A meeting's documents, one of them blocked. They are made up.
import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, test } from 'vitest';
import type { Paper } from '../../archive';
import { Blocked, Papers } from './Papers';

afterEach(cleanup);

const agenda: Paper = { id: '2031-05-06-board-agenda', title: 'Agenda', date: '2031-05-06', kind: 'board', blocked: false };
const minutes: Paper = { id: '2031-05-06-board-minutes', title: 'Minutes', date: '2031-05-06', kind: 'board', blocked: true };

test('a blocked document is named, with no way to open it, and the page says where else to ask', () => {
  render(<><Blocked papers={[agenda, minutes]} /><Papers papers={[agenda, minutes]} /></>);
  expect(screen.getAllByRole('link').map((each) => each.getAttribute('href'))).toEqual(['/api/governance/archive/files/2031-05-06-board-agenda']);
  expect(screen.getByText('Minutes (blocked)')).toBeTruthy();
  expect(document.body.innerHTML).not.toContain(minutes.id);
  expect(document.body.textContent).toMatch(/sensitive data.*records request to the General Manager/);
});

test('nothing is said of blocking where nothing is blocked', () => {
  render(<Blocked papers={[agenda]} />);
  expect(document.body.textContent).toBe('');
});
