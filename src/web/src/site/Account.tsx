'use client';

// The masthead's one action: Sign in, or once signed in, who you are, with the ways out.

import { usePathname } from 'next/navigation';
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
function DeleteAccount({ open, onClose }: { open: boolean; onClose: () => void }) {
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

export function Account({ me: arrived }: { me: Me | null }) {
  const me = useMe(arrived);
  const path = usePathname();
  const profile = useRef<HTMLDetailsElement>(null);
  const [deleting, setDeleting] = useState(false);

  // The menu closes on a click outside it, and on Escape.
  useEffect(() => {
    const onClick = (event: MouseEvent): void => {
      const menu = profile.current;
      if (menu?.open && !menu.contains(event.target as Node)) menu.open = false;
    };
    const onKey = (event: KeyboardEvent): void => {
      const menu = profile.current;
      if (event.key === 'Escape' && menu?.open && !deleting) {
        menu.open = false;
        menu.querySelector('summary')?.focus();
      }
    };
    document.addEventListener('click', onClick);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('click', onClick);
      document.removeEventListener('keydown', onKey);
    };
  }, [deleting]);

  // Signing in ends on the page it began on.
  if (me === null) return <div className="account"><Button href={path === '/' ? '/signin' : `/signin?return=${encodeURIComponent(path)}`}>Sign in</Button></div>;

  const name = me.name || me.email || 'Signed in';
  return (
    <div className="account">
      <details className="profile" ref={profile}>
        <summary className="es-btn es-btn--secondary es-btn--md" aria-label="Your account"><span>{name.split(/\s+/)[0] ?? name}</span></summary>
        <div className="profile-menu">
          <p className="es-eyebrow">Signed in as</p>
          <p className="profile-name">{name}</p>
          {me.email && me.email !== name ? <p className="profile-email">{me.email}</p> : null}
          {me.member ? <Button variant="secondary" block className="profile-results" href="/profile">Profile</Button> : null}
          {me.results ? <Button variant="secondary" block className="profile-results" href="/results">Survey results</Button> : null}
          <form method="post" action="/signout">
            <Button type="submit" variant="secondary" block>Sign out</Button>
          </form>
          <Button
            variant="quiet" block className="profile-delete"
            onClick={() => {
              if (profile.current) profile.current.open = false;
              setDeleting(true);
            }}
          >Delete my account</Button>
        </div>
      </details>
      <DeleteAccount open={deleting} onClose={() => setDeleting(false)} />
    </div>
  );
}
