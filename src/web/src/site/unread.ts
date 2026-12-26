'use client';

// How much is new in Messages, wherever on the site someone is, and hearing
// of changes as they happen. One page holds one connection open, whoever on
// it is listening.

import { useEffect, useSyncExternalStore } from 'react';
import { read } from '../api';

let count = 0;
let asked = 0;
const watching = new Set<() => void>();

/** Asks how much is new. An answer that a later one has overtaken is dropped. */
export async function refreshUnread(): Promise<void> {
  const mine = ++asked;
  const now = await read<{ count: number }>('/api/messages/unread');
  if (mine !== asked || typeof now?.count !== 'number' || now.count === count) return;
  count = now.count;
  for (const tell of watching) tell();
}

const hearing = new Set<(what: string) => void>();
let events: EventSource | null = null;

/** Opens the connection if it isn't. A browser gives one up for good when the service answers it with an error, as it can while restarting. */
function connect(): void {
  if (typeof EventSource === 'undefined' || (events && events.readyState !== EventSource.CLOSED)) return;
  events = new EventSource('/api/messages/events');
  events.onmessage = (event: MessageEvent<string>) => {
    for (const tell of hearing) tell(event.data);
  };
}

/** Hears of each change: the conversation it was in, or `list`. Returns how to stop. */
export function hearChanges(tell: (what: string) => void): () => void {
  hearing.add(tell);
  connect();
  return () => {
    hearing.delete(tell);
    if (hearing.size > 0) return;
    events?.close();
    events = null;
  };
}

const watch = (tell: () => void): (() => void) => {
  watching.add(tell);
  return () => watching.delete(tell);
};

/** How much is new, kept current while `on`, and told in the tab's title too. */
export function useUnread(on: boolean): number {
  const now = useSyncExternalStore(watch, () => count, () => 0);
  const shown = on ? now : 0;

  useEffect(() => {
    if (!on) return;
    let soon: ReturnType<typeof setTimeout> | undefined;
    // A moment's wait lets an open conversation be marked read first, so the count doesn't flicker.
    const stopHearing = hearChanges(() => {
      clearTimeout(soon);
      soon = setTimeout(() => void refreshUnread(), 400);
    });
    const catchUp = (): void => {
      if (document.visibilityState !== 'visible') return;
      connect();
      void refreshUnread();
    };
    document.addEventListener('visibilitychange', catchUp);
    const every = setInterval(catchUp, 60_000);
    void refreshUnread();
    return () => {
      stopHearing();
      clearTimeout(soon);
      clearInterval(every);
      document.removeEventListener('visibilitychange', catchUp);
    };
  }, [on]);

  // The title is each page's own, so the count is put back in front whenever a page sets it.
  useEffect(() => {
    const mark = (): void => {
      const own = document.title.replace(/^\(\d+\+?\) /, '');
      const wanted = shown > 0 ? `(${shown > 99 ? '99+' : shown}) ${own}` : own;
      if (own && document.title !== wanted) document.title = wanted;
    };
    mark();
    const titles = new MutationObserver(mark);
    titles.observe(document.head, { childList: true, subtree: true, characterData: true });
    return () => titles.disconnect();
  }, [shown]);

  return shown;
}
