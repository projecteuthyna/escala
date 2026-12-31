'use client';

// Who is here, and the one question that can't be taken back.

import { useEffect, useState } from 'react';
import { type Me, send, whoIsHere } from '../api';
import { Confirm } from './Confirm';

/**
 * Who is here. The page arrives knowing, from the server; the browser then
 * asks once for itself, which is also what keeps a session that is in use
 * from running out.
 */
export function useMe(arrived: Me | null): Me | null {
  const [me, setMe] = useState(arrived);
  // Drawn again after they changed something of theirs, the page knows better than it did.
  useEffect(() => setMe(arrived), [arrived]);
  useEffect(() => {
    void whoIsHere().then((now) => {
      if (now !== undefined) setMe(now);
    });
  }, []);
  return me;
}

/** Deleting the account, once they are sure. */
export function DeleteAccount({ open, onClose }: { open: boolean; onClose: () => void }) {
  async function remove(): Promise<boolean> {
    const problem = await send('/api/me/delete');
    if (problem !== null && problem !== 401) return false;
    window.location.assign('/');
    return true;
  }
  return (
    <Confirm open={open} title="Delete your account?" keep="Keep my account" act="Delete my account"
      failure="The account wasn’t deleted. Try again in a moment." onAct={remove} onClose={onClose}>
      <p>This deletes your Inside Escala account for good and signs you out. Your profile and everything you’ve written in Messages go with it.</p>
      <p>Your private conversations are deleted for the other person too.</p>
      <p>Survey answers and suggestions stay. They’re kept without your name, so we can’t tell which were yours.</p>
      <p>
        If you’ve used Sign in with Apple, Apple keeps Inside Escala on its list until you remove it. Go
        to <a href="https://account.apple.com" target="_blank" rel="noreferrer">account.apple.com</a> and
        choose Sign-In & Security, then Sign in with Apple.
      </p>
    </Confirm>
  );
}
