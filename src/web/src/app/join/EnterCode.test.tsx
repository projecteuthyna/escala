// Beginning an account without an invitation's link. The server is made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { EnterCode } from './EnterCode';

const router = { push: vi.fn() };
vi.mock('next/navigation', () => ({ useRouter: () => router }));

let asked: string[];
let standing: string | null;
const leave = vi.fn();
beforeEach(() => {
  asked = [];
  standing = 'good';
  router.push.mockClear();
  leave.mockClear();
  vi.stubGlobal('fetch', async (path: string) => {
    asked.push(path);
    return standing ? Response.json({ standing }) : new Response(null, { status: 503 });
  });
});
afterEach(cleanup);
const user = userEvent.setup();
const enter = async (code: string): Promise<void> => {
  await user.type(screen.getByLabelText('Invitation link or code'), code);
  await user.click(screen.getByRole('button', { name: 'Continue' }));
};

test('a good code goes on to make an account, and comes back by the invitation', async () => {
  render(<EnterCode to="/" signedIn={false} leave={leave} />);
  await enter('k7mp 4tq9');
  await waitFor(() => expect(leave).toHaveBeenCalledWith('/signin?return=%2Fjoin%2FK7MP4TQ9&create=1'));
  expect(asked).toEqual(['/api/invitations/K7MP4TQ9']);
});

test('someone signed in goes straight to the invitation', async () => {
  render(<EnterCode to="/rooms/r1" signedIn leave={leave} />);
  expect(screen.queryByText('Sign in')).toBeNull();
  await enter('K7MP4TQ9');
  await waitFor(() => expect(router.push).toHaveBeenCalledWith('/join/K7MP4TQ9?to=%2Frooms%2Fr1'));
  expect(leave).not.toHaveBeenCalled();
});

test.each([
  ['none', 'That invitation code didn’t match. Check it and try again.'],
  ['over', 'That invitation can’t be used anymore.'],
  [null, 'Something went wrong. Try again in a moment.'],
])('a code that is not good says so before anyone makes an account (%s)', async (answer, said) => {
  standing = answer;
  render(<EnterCode to="/" signedIn={false} leave={leave} />);
  await enter('wrong123');
  expect(await screen.findByText(said)).toBeTruthy();
  expect(leave).not.toHaveBeenCalled();
});
