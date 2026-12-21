// The survey's rules, as someone taking it meets them. The server is made up.
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { Survey } from './Survey';

let sent: Array<{ path: string; body: unknown }>;
let answer: number;

beforeEach(() => {
  sent = [];
  answer = 204;
  window.scrollTo = () => {};
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push({ path, body: JSON.parse(String(init?.body)) });
    return new Response(null, { status: answer });
  });
});
afterEach(cleanup);

const user = userEvent.setup();
const press = (name: string): Promise<void> => user.click(screen.getByRole('button', { name }));
const heading = (): string => screen.getByRole('heading', { level: 1 }).textContent ?? '';

test('with nothing to choose between, the third question is skipped and the fourth keeps its number', async () => {
  render(<Survey signedIn={false} />);
  await press('Start the survey');
  await press('Next');
  await press('Next');

  expect(screen.getByText('Question 4 of 4')).toBeTruthy();
  expect(heading()).toContain('anything else');
});

test('what was answered is sent once, at Finish', async () => {
  render(<Survey signedIn={false} />);
  await press('Start the survey');
  await user.type(screen.getByRole('textbox'), 'A walking group.');
  await press('Next');
  await user.click(screen.getByRole('checkbox', { name: /resident events/ }));
  await user.click(screen.getByRole('checkbox', { name: /board decisions/ }));
  await user.type(screen.getByRole('textbox', { name: 'Something else' }), 'A book swap');
  await press('Next');
  expect(sent).toEqual([]);

  // What was chosen, what was written in, and the first answer are all on offer.
  expect(screen.getAllByRole('radio')).toHaveLength(4);
  await user.click(screen.getByRole('radio', { name: 'A book swap' }));
  await user.type(screen.getByRole('textbox'), 'Nobody knows who to ask.');
  await press('Next');
  await press('Finish');

  expect(heading()).toBe('Thank you.');
  expect(sent).toEqual([{
    path: '/api/survey',
    body: { wants: 'A walking group.', uses: ['events', 'board'], usesOther: 'A book swap', mattersMost: 'other', inTheWay: 'Nobody knows who to ask.', anythingElse: '' },
  }]);
});

test('"None of these" stands alone', async () => {
  render(<Survey signedIn={false} />);
  await press('Start the survey');
  await press('Next');
  await user.click(screen.getByRole('checkbox', { name: /resident events/ }));
  await user.click(screen.getByRole('checkbox', { name: 'None of these' }));

  expect((screen.getByRole('checkbox', { name: /resident events/ }) as HTMLInputElement).checked).toBe(false);
  await press('Next');
  await press('Finish');

  expect(sent[0]?.body).toMatchObject({ uses: ['none'], usesOther: '', mattersMost: '' });
});

test('answers that did not go through keep the person on the question, with the reason', async () => {
  answer = 429;
  render(<Survey signedIn={false} />);
  await press('Start the survey');
  await press('Next');
  await press('Next');
  await press('Finish');

  expect(screen.getByRole('alert').textContent).toContain('Try again tomorrow');
  expect(heading()).toContain('anything else');
});

test('someone signed in is not asked, at the end, to create an account', async () => {
  render(<Survey signedIn />);
  await press('Start the survey');
  await press('Next');
  await press('Next');
  await press('Finish');

  expect(screen.getByRole('link', { name: 'Done' })).toBeTruthy();
  expect(screen.queryByText(/Create an account/)).toBeNull();
});
