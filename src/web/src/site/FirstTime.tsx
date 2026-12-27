'use client';

// The last step in: who they are to their neighbors. It asks for what
// neighbors find each other by; the rest of a profile can wait.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { send } from '../api';
import { Button, Field } from '../../design/components/index.js';
import type { Profile } from '../membership';
import { Invitation } from './Invitation';
import { Av } from './People';

export function FirstTime({ arrived }: { arrived: Profile }) {
  const router = useRouter();
  const [name, setName] = useState(arrived.name);
  const [unit, setUnit] = useState(arrived.unit);
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);

  async function keep(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (busy || !name.trim()) return;
    setBusy(true);
    setFailed(false);
    const { email, phone, about } = arrived;
    // The page this was a step toward is at this same address, and is drawn once the server knows them.
    if ((await send('/api/membership/profile', { name, unit, email, phone, about })) === null) return router.refresh();
    setFailed(true);
    setBusy(false);
  }

  return (
    <Invitation foot={false}>
      <h1>You’re in.</h1>
      <p className="in-line">This is how neighbors will see you.</p>
      <div className="in-you"><Av id={arrived.id} name={name.trim() || arrived.name} size="lg" /></div>
      <form className="in-form" onSubmit={(event) => void keep(event)}>
        <Field label="Name" required maxLength={80} autoComplete="name" value={name} onChange={(event) => setName(event.target.value)} />
        <Field label="Unit" hint="Leave it out if you like." maxLength={20} autoComplete="off" value={unit} onChange={(event) => setUnit(event.target.value)} />
        {failed ? <p className="in-problem" role="alert">That wasn’t saved. Try again in a moment.</p> : null}
        <Button type="submit" size="lg" shape="pill" block disabled={busy || !name.trim()}>Continue</Button>
      </form>
    </Invitation>
  );
}
