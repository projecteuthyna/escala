// A survey's rules, as someone taking it meets them, on the first survey's
// own definition. The server is made up.
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import definition from '../../../../../../data/surveys/resident-app.json';
import type { Definition } from '../../../surveys';
import { Survey } from './Survey';

const survey = definition as Definition;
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
const take = (signedIn = false, name: string | null = null): void => {
  render(<Survey slug="resident-app" state="open" survey={survey} signedIn={signedIn} name={name} />);
};

test('with nothing to choose between, the third screen is skipped and the fourth keeps its number', async () => {
  take();
  await press('Start the survey');
  await press('Next');
  await press('Next');

  expect(screen.getByText('Question 4 of 4')).toBeTruthy();
  expect(heading()).toContain('anything else');
});

test('what was answered is sent once, at Finish, one entry for each question', async () => {
  take();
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
    path: '/api/surveys/resident-app/answers',
    body: {
      wants: 'A walking group.', uses: { picked: ['events', 'board'], other: 'A book swap' },
      most: 'other', 'in-the-way': 'Nobody knows who to ask.', else: '',
    },
  }]);
});

test('"None of these" stands alone', async () => {
  take();
  await press('Start the survey');
  await press('Next');
  await user.click(screen.getByRole('checkbox', { name: /resident events/ }));
  await user.click(screen.getByRole('checkbox', { name: 'None of these' }));

  expect((screen.getByRole('checkbox', { name: /resident events/ }) as HTMLInputElement).checked).toBe(false);
  await press('Next');
  await press('Finish');

  expect(sent[0]?.body).toMatchObject({ uses: { picked: ['none'], other: '' }, most: '' });
});

test('a choice that is no longer on offer is not sent', async () => {
  take();
  await press('Start the survey');
  await press('Next');
  await user.click(screen.getByRole('checkbox', { name: /resident events/ }));
  await press('Next');
  await user.click(screen.getByRole('radio', { name: /resident events/ }));
  await user.type(screen.getByRole('textbox'), 'The lobby board.');
  await press('Back');
  await user.click(screen.getByRole('checkbox', { name: /resident events/ }));
  await press('Next');
  await press('Finish');

  expect(sent[0]?.body).toMatchObject({ uses: { picked: [], other: '' }, most: '', 'in-the-way': '' });
});

test('answers that did not go through keep the person on the question, with the reason', async () => {
  answer = 429;
  take();
  await press('Start the survey');
  await press('Next');
  await press('Next');
  await press('Finish');

  expect(screen.getByRole('alert').textContent).toContain('Try again tomorrow');
  expect(heading()).toContain('anything else');
});

test('someone signed in is greeted by name and is not asked, at the end, to create an account', async () => {
  take(true, 'Ada');
  expect(screen.getByText('Hello, Ada.')).toBeTruthy();
  await press('Start the survey');
  await press('Next');
  await press('Next');
  await press('Finish');

  expect(screen.getByRole('link', { name: 'Done' })).toBeTruthy();
  expect(screen.queryByText(/Create an account/)).toBeNull();
});

test('a survey that has closed says so and asks nothing', () => {
  render(<Survey slug="resident-app" state="closed" survey={survey} signedIn={false} />);

  expect(screen.getByText('This survey has closed.')).toBeTruthy();
  expect(screen.queryByRole('button', { name: 'Start the survey' })).toBeNull();
});
