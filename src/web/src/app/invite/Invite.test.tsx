// A member's own invitation as they use it. The server and the people are made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { SignUpLink } from '../../membership';
import { Invite } from './Invite';

const link: SignUpLink = { code: 'K7MP4TQ9', name: 'Ada Example', named: true, joined: 2 };
let sent: unknown[];
let status: number;
let copied: string[];
let user: ReturnType<typeof userEvent.setup>;
beforeEach(() => {
  sent = [];
  status = 200;
  copied = [];
  user = userEvent.setup();
  vi.spyOn(navigator.clipboard, 'writeText').mockImplementation(async (text) => void copied.push(text));
  HTMLDialogElement.prototype.showModal ??= function show(this: HTMLDialogElement) { this.open = true; };
  HTMLDialogElement.prototype.close ??= function close(this: HTMLDialogElement) { this.open = false; };
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    sent.push([path, JSON.parse(String(init?.body))]);
    return Response.json({ ...link, code: 'NEWCODE2' }, { status });
  });
});
afterEach(() => {
  cleanup();
  Reflect.deleteProperty(navigator, 'share');
});

const address = (code: string): string => `${window.location.origin}/join/${code}`;

test('the message and the link are each copied', async () => {
  render(<Invite arrived={link} />);
  await user.click(screen.getByRole('button', { name: 'Copy message' }));
  await user.click(screen.getByRole('button', { name: 'Copy link only' }));
  expect(copied[0]).toMatch(/^Come join me on Inside Escala\./);
  expect(copied[0]!.endsWith(` ${address('K7MP4TQ9')}`)).toBe(true);
  expect(copied[1]).toBe(address('K7MP4TQ9'));
  expect(screen.queryByRole('button', { name: 'Share' })).toBeNull();
});

test('where the device can share, that comes first, and closing it is nothing wrong', async () => {
  const share = vi.fn().mockResolvedValueOnce(undefined).mockRejectedValueOnce(new DOMException('', 'AbortError')).mockRejectedValueOnce(new DOMException('', 'NotAllowedError'));
  Object.defineProperty(navigator, 'share', { value: share, configurable: true });
  render(<Invite arrived={link} />);
  const button = await screen.findByRole('button', { name: 'Share' });
  await user.click(button);
  expect(share).toHaveBeenCalledWith({ text: expect.stringMatching(/^Come join me/), url: address('K7MP4TQ9') });
  await user.click(button);
  expect(screen.queryByRole('alert')).toBeNull();
  await user.click(button);
  expect((await screen.findByRole('alert')).textContent).toMatch(/didn’t open/);
});

test('leaving the name off changes what a neighbor will see, and stays put when it didn’t go through', async () => {
  render(<Invite arrived={link} />);
  expect(screen.getByText('Ada Example invited you to Inside Escala.')).toBeTruthy();
  await user.click(screen.getByRole('switch', { name: 'Show my name' }));
  expect(sent).toEqual([['/api/membership/link/named', { on: false }]]);
  expect(await screen.findByText('A neighbor invited you to Inside Escala.')).toBeTruthy();
  status = 500;
  await user.click(screen.getByRole('switch', { name: 'Show my name' }));
  expect(await screen.findByRole('alert')).toBeTruthy();
  expect(screen.getByText('A neighbor invited you to Inside Escala.')).toBeTruthy();
});

test('a new link takes the place of the one before, once they are sure', async () => {
  render(<Invite arrived={link} />);
  await user.click(screen.getByRole('button', { name: 'Make a new link' }));
  expect(sent).toEqual([]);
  await user.click(screen.getAllByRole('button', { name: 'Make a new link' }).at(-1)!);
  expect(sent).toEqual([['/api/membership/link/new', {}]]);
  await waitFor(() => expect(screen.getByText(/\/join\/NEWCODE2$/)).toBeTruthy());
});

test('how many have joined is a number and nothing more, and an account with no name has none to show', () => {
  const { rerender } = render(<Invite arrived={link} />);
  expect(screen.getByText('Two neighbors have joined with your invitation.')).toBeTruthy();
  rerender(<Invite key="none" arrived={{ ...link, name: '', named: true, joined: 0 }} />);
  expect(screen.queryByText(/joined with your invitation/)).toBeNull();
  expect(screen.queryByRole('switch')).toBeNull();
  rerender(<Invite key="down" arrived={null} />);
  expect(screen.getByRole('status').textContent).toMatch(/didn’t open/);
});
