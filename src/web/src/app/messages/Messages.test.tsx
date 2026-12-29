// Messages as someone uses them: the list, opening a conversation, and
// saying something. The server and the people are made up.
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Conversation, Listing } from '../../messages';
import { Frame } from '../../site/Frame';
import { Messages } from './Messages';

const pushed = vi.hoisted(() => vi.fn());
vi.mock('next/navigation', () => ({ usePathname: () => '/', useRouter: () => ({ push: pushed, refresh: () => {} }) }));
vi.mock('next/link', () => ({ default: ({ href, children }: { href: string; children: React.ReactNode }) => <a href={href}>{children}</a> }));

const ada = { id: 'a1', name: 'Ada Example' };
const room = 'r1';
const listing: Listing = {
  me: ada,
  conversations: [{ id: room, kind: 'room', name: 'Dog owners', purpose: 'Walks and sitters', open: true, people: 2, lastText: 'Anyone walking at six?', lastBy: 'Grace Example', lastMine: false, lastAt: '2026-06-10T17:00:00Z', unread: 2 }],
  invitations: [{ id: 'r2', name: 'Book club', purpose: '', people: 4, invitedBy: 'Linus Example' }],
};
let conversation: Conversation;
let sent: Array<{ path: string; body: unknown }>;

beforeEach(() => {
  sent = [];
  window.history.replaceState(null, '', '/messages');
  pushed.mockClear();
  conversation = {
    id: room, kind: 'room', name: 'Dog owners', purpose: 'Walks and sitters', open: true, role: 'member', readTo: 1, more: false, away: false,
    people: [{ id: 'g1', name: 'Grace Example', role: 'owner' }, { ...ada, role: 'member' }],
    messages: [
      { id: 1, kind: 'joined', by: ada.id, byName: ada.name, mine: true, text: '', at: '2026-06-10T16:00:00Z' },
      { id: 2, kind: 'said', by: 'g1', byName: 'Grace Example', mine: false, text: 'Anyone walking at six?', at: '2026-06-10T17:00:00Z' },
    ],
  };
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    const json = (value: unknown): Response => new Response(JSON.stringify(value), { status: 200, headers: { 'content-type': 'application/json' } });
    if (init?.method === 'POST') {
      const body = init.body ? JSON.parse(String(init.body)) : undefined;
      sent.push({ path, body });
      if (path.endsWith('/messages')) {
        conversation.messages.push({ id: 3, kind: 'said', by: ada.id, byName: ada.name, mine: true, text: body.text, at: '2026-06-10T17:01:00Z' });
        return json({ id: 3 });
      }
      if (path === '/api/membership/link') return json({ code: 'ABCD2345', expiresOn: '2030-03-31', left: 6 });
      return new Response(null, { status: 204 });
    }
    if (path.startsWith('/api/messages/conversations/')) return json(conversation);
    if (path === '/api/messages/unread') return json({ count: 3 });
    if (path.startsWith('/api/messages/find')) return json({ people: [{ id: 'g1', name: 'Grace Example', unit: '1204' }], rooms: [] });
    return json(listing);
  });
});
afterEach(cleanup);

const user = userEvent.setup();

test('the list shows what is new and who has asked you in', () => {
  render(<Messages arrived={listing} first={null} />);

  expect(screen.getByText('Dog owners')).toBeTruthy();
  expect(screen.getByText('Grace: Anyone walking at six?')).toBeTruthy();
  expect(screen.getByLabelText('2 new')).toBeTruthy();
  expect(screen.getByText('Linus Example invited you')).toBeTruthy();
});

test('opening a conversation reads it, marks it read, and what is written is sent', async () => {
  render(<Messages arrived={listing} first={null} />);

  await user.click(screen.getByRole('button', { name: /Dog owners/ }));
  await screen.findByText('Ada Example joined');
  expect(screen.getByText('New')).toBeTruthy();
  await waitFor(() => expect(sent).toContainEqual({ path: `/api/messages/conversations/${room}/read`, body: { to: 2 } }));

  await user.type(screen.getByLabelText('Message Dog owners'), 'I am.{Enter}');

  await screen.findByText('I am.');
  expect(sent).toContainEqual({ path: `/api/messages/conversations/${room}/messages`, body: { text: 'I am.' } });
  expect((screen.getByLabelText('Message Dog owners') as HTMLTextAreaElement).value).toBe('');
});

test('accepting an invitation joins the room', async () => {
  render(<Messages arrived={listing} first={null} />);

  await user.click(screen.getByRole('button', { name: 'Join' }));

  await waitFor(() => expect(sent.map((s) => s.path)).toContain('/api/messages/conversations/r2/join'));
});

test('a new message goes to a neighbor or a room, and a room can be started from there', async () => {
  render(<Messages arrived={listing} first={null} />);
  await user.click(screen.getByRole('button', { name: 'New message' }));

  // Everyone is there before anything is typed, and a unit narrows it.
  await screen.findByRole('button', { name: /Grace Example/ });
  await user.type(screen.getByLabelText('To'), 'unit 99');
  expect(screen.queryByRole('button', { name: /Grace Example/ })).toBeNull();
  expect(screen.getByText('No neighbors or rooms match.')).toBeTruthy();
  expect(screen.getByRole('button', { name: /Start a room/ })).toBeTruthy();
  await user.clear(screen.getByLabelText('To'));
  await user.type(screen.getByLabelText('To'), 'unit 12');
  await user.click(screen.getByRole('button', { name: /Grace Example/ }));

  await waitFor(() => expect(sent).toContainEqual({ path: '/api/messages/direct', body: { person: 'g1' } }));
});

test('a neighbor found by unit opens their profile', async () => {
  render(<Messages arrived={listing} first={null} />);

  await user.type(screen.getByRole('searchbox'), '1204');
  await user.click(await screen.findByRole('button', { name: /Grace Example.*Unit 1204/ }));

  expect(pushed).toHaveBeenCalledWith('/neighbors/g1');
});

test('what is new shows on Messages from any page, and in the title', async () => {
  document.title = 'Governance · Inside Escala';
  const me = { id: 'a1', name: 'Ada Example', email: 'ada@example.com', admin: false, messages: true, member: true };
  const { unmount } = render(<Frame me={me}>The page</Frame>);

  expect(await screen.findByLabelText('3 new')).toBeTruthy();
  await waitFor(() => expect(document.title).toBe('(3) Governance · Inside Escala'));
  unmount();
});

test('Every app is in the frame for everyone, signed in or not, and the account takes the place of Sign in', () => {
  const { unmount } = render(<Frame me={null}>The page</Frame>);
  for (const app of ['Messages', 'Governance']) expect(screen.getByRole('link', { name: app })).toBeTruthy();
  expect(screen.queryByRole('link', { name: 'Polls' })).toBeNull();
  expect(screen.getByRole('link', { name: 'Sign in' })).toBeTruthy();
  expect(screen.queryByText('Membership')).toBeNull();

  unmount();
  render(<Frame me={{ name: 'Ada Example', email: 'ada@example.com', admin: false, messages: false, member: false }}>The page</Frame>);
  expect(screen.getByRole('link', { name: 'Messages' })).toBeTruthy();
  expect(screen.getByRole('link', { name: 'Your account, Ada Example' }).getAttribute('href')).toBe('/account');
  expect(screen.queryByRole('link', { name: 'Sign in' })).toBeNull();
});

test('a message of one’s own can be deleted, once it is asked for twice', async () => {
  HTMLDialogElement.prototype.showModal ??= function showModal(this: HTMLDialogElement) { this.open = true; };
  HTMLDialogElement.prototype.close ??= function close(this: HTMLDialogElement) {
    this.open = false;
    (document.activeElement as HTMLElement).blur();
    this.dispatchEvent(new Event('close'));
  };
  conversation.messages.push({ id: 3, kind: 'said', by: ada.id, byName: ada.name, mine: true, text: 'Not me.', at: '2026-06-10T17:01:00Z' });
  render(<Messages arrived={listing} first={room} />);
  await screen.findByText('Not me.');

  // Only one's own has the button.
  await user.click(screen.getByRole('button', { name: 'Delete this message' }));
  expect(sent.some((s) => s.path.endsWith('/delete'))).toBe(false);
  await user.click(screen.getByRole('button', { name: 'Delete it' }));

  await waitFor(() => expect(screen.queryByText('Not me.')).toBeNull());
  expect(sent.map((s) => s.path)).toContain(`/api/messages/conversations/${room}/messages/3/delete`);
  await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('region', { name: 'What’s been said' })));
});

test('what a neighbor says while the page is open is there for a screen reader to say', async () => {
  render(<Messages arrived={listing} first={room} />);
  await screen.findByText('Anyone walking at six?');
  const heard = document.querySelector('[aria-live="polite"]');
  expect(heard?.textContent).toBe('');

  conversation.messages.push({ id: 4, kind: 'said', by: 'g1', byName: 'Grace Example', mine: false, text: 'Or seven?', at: '2026-06-10T17:02:00Z' });
  document.dispatchEvent(new Event('visibilitychange'));

  await waitFor(() => expect(heard?.textContent).toBe('Grace Example: Or seven?'));
});

test('a message deleted from an earlier page goes from the screen', async () => {
  const latest = conversation.messages;
  let before = [{ ...latest[1]!, id: -1, text: 'Long ago.' }, { ...latest[1]!, id: 0, text: 'A while ago.' }];
  const plain = fetch;
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    if (!path.startsWith('/api/messages/conversations/') || init?.method === 'POST') return plain(path, init);
    const page = path.includes('before=') ? { ...conversation, messages: before, more: false } : { ...conversation, more: true };
    return new Response(JSON.stringify(page), { status: 200, headers: { 'content-type': 'application/json' } });
  });
  render(<Messages arrived={listing} first={room} />);
  await user.click(await screen.findByRole('button', { name: 'Earlier messages' }));
  await screen.findByText('Long ago.');

  before = before.slice(1);
  document.dispatchEvent(new Event('visibilitychange'));

  await waitFor(() => expect(screen.queryByText('Long ago.')).toBeNull());
  expect(screen.getByText('A while ago.')).toBeTruthy();
});

test('a neighbor who is not here yet can be sent a sign-up link', async () => {
  render(<Messages arrived={listing} first={null} />);
  await user.click(screen.getByRole('button', { name: 'New message' }));
  await user.type(screen.getByLabelText('To'), 'nobody');
  await user.click(await screen.findByRole('button', { name: /Don’t see them/ }));

  expect(sent).toEqual([{ path: '/api/membership/link', body: {} }]);
  expect((await screen.findByText('ABCD2345')).parentElement?.textContent).toMatch(/\/join\/ABCD2345$/);
  expect(screen.getByText('Send it to a neighbor so they can sign up.')).toBeTruthy();
  // The row that was pressed is gone, so the keyboard's place moves to what came of it.
  expect(document.activeElement).toBe(screen.getByRole('button', { name: 'Copy' }));
});

test('looking for someone to ask into a new room offers the link without starting the room', async () => {
  render(<Messages arrived={listing} first={null} start />);
  await user.type(screen.getByLabelText('Name'), 'Bridge night');
  await user.type(screen.getByLabelText(/Invite neighbors/), 'gr');
  await user.click(await screen.findByRole('button', { name: /Don’t see them/ }));

  expect(await screen.findByText('Send it to a neighbor so they can sign up. Then you can invite them.')).toBeTruthy();
  expect(sent).toEqual([{ path: '/api/membership/link', body: {} }]);
});

test('a conversation with someone who turned Messages off is read and not written in', async () => {
  conversation = {
    ...conversation, id: room, kind: 'direct', name: '', purpose: '', with: { id: 'g1', name: 'Grace Example' }, away: true, people: [{ ...ada, role: 'member' }],
  };
  render(<Messages arrived={{ ...listing, conversations: [{ ...listing.conversations[0]!, kind: 'direct', name: '', purpose: '', with: { id: 'g1', name: 'Grace Example' } }] }} first={room} />);

  expect(await screen.findByText('Grace Example isn’t in Messages right now, so you can’t write to them.')).toBeTruthy();
  expect(screen.getAllByText('Anyone walking at six?').length).toBeGreaterThan(0);
  expect(screen.queryByLabelText('Message Grace Example')).toBeNull();
  expect(screen.queryByRole('button', { name: 'Grace Example, details' })).toBeNull();
});
