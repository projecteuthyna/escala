'use client';

// Who is here, and the one question that can't be taken back.

import { useEffect, useRef, useState } from 'react';
import { type Me, send, whoIsHere } from '../api';
import { Button } from '../../design/components/index.js';

/**
 * Who is here. The page arrives knowing, from the server; the browser then
 * asks once for itself, which is also what keeps a session that is in use
 * from running out.
 */
export function useMe(arrived: Me | null): Me | null {
  const [me, setMe] = useState(arrived);
  useEffect(() => {
    void whoIsHere().then((now) => {
      if (now !== undefined) setMe(now);
    });
  }, []);
  return me;
}

/** The one question that can't be taken back. */
export function DeleteAccount({ open, onClose }: { open: boolean; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);
  useEffect(() => {
    if (open && !dialog.current?.open) {
      setFailed(false);
      dialog.current?.showModal();
    }
    if (!open && dialog.current?.open) dialog.current.close();
  }, [open]);

  async function remove(): Promise<void> {
    setBusy(true);
    setFailed(false);
    const problem = await send('/api/me/delete');
    if (problem === null || problem === 401) {
      window.location.assign('/');
      return;
    }
    setFailed(true);
    setBusy(false);
  }

  return (
    <dialog className="confirm" ref={dialog} aria-labelledby="delete-title" onClose={onClose}>
      <h2 id="delete-title">Delete your account?</h2>
      <p>This removes your Inside Escala account for good and signs you out. You can sign up again later, as a new account.</p>
      {failed ? <p className="confirm-error" role="alert">The account wasn’t deleted. Try again in a moment.</p> : null}
      <div className="confirm-actions">
        <Button variant="secondary" onClick={onClose}>Keep my account</Button>
        <Button variant="danger" disabled={busy} onClick={() => void remove()}>Delete my account</Button>
      </div>
    </dialog>
  );
}
