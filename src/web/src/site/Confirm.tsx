'use client';

// A question asked before something that can't be taken back, or that someone should mean to do.

import { type ReactNode, useEffect, useId, useRef, useState } from 'react';
import { Button } from '../../design/components/index.js';

/** `onAct` answers whether it was done. When it wasn't, the question stays, with `failure`. */
export function Confirm({ open, title, keep, act, failure, tone = 'danger', onAct, onClose, children }: {
  open: boolean; title: string; keep: string; act: string; failure: string; tone?: 'danger' | 'primary'; onAct: () => Promise<boolean>; onClose: () => void; children: ReactNode;
}) {
  const id = useId();
  const dialog = useRef<HTMLDialogElement>(null);
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);
  useEffect(() => {
    if (open && !dialog.current?.open) {
      setFailed(false);
      setBusy(false);
      dialog.current?.showModal();
    }
    if (!open && dialog.current?.open) dialog.current.close();
  }, [open]);

  async function go(): Promise<void> {
    setBusy(true);
    setFailed(false);
    if (await onAct()) return;
    setFailed(true);
    setBusy(false);
  }

  return (
    <dialog className="confirm" ref={dialog} aria-labelledby={id} onClose={onClose}>
      <h2 id={id}>{title}</h2>
      {children}
      {failed ? <p className="confirm-error" role="alert">{failure}</p> : null}
      <div className="confirm-actions">
        <Button variant="secondary" onClick={onClose}>{keep}</Button>
        <Button variant={tone} disabled={busy} onClick={() => void go()}>{act}</Button>
      </div>
    </dialog>
  );
}
