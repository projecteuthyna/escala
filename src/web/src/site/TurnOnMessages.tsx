'use client';

// What someone finds in Messages until they turn it on: what it is for, what
// neighbors find each other by, and what turning it on means.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { send } from '../api';
import { Button, Field } from '../../design/components/index.js';
import type { Profile } from '../membership';
import { Invitation } from './Invitation';

export function TurnOnMessages({ arrived }: { arrived: Profile }) {
  const router = useRouter();
  const [name, setName] = useState(arrived.name);
  const [unit, setUnit] = useState(arrived.unit);
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);

  async function turnOn(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (busy || !name.trim()) return;
    setBusy(true);
    setFailed(false);
    const { email, phone, about } = arrived;
    // Who they are first, so nobody finds them under a name they were changing.
    const problem = (await send('/api/membership/profile', { name, unit, email, phone, about })) ?? (await send('/api/membership/messages', { on: true }));
    // The page they came for is at this same address, and is drawn once the server knows.
    if (problem === null) return router.refresh();
    setFailed(true);
    setBusy(false);
  }

  return (
    <Invitation within foot={false}>
      <h1>Talk with your neighbors</h1>
      <p className="in-line">Message a neighbor, or join a room.</p>
      <form className="in-form" onSubmit={(event) => void turnOn(event)}>
        <Field label="Name" required maxLength={80} autoComplete="name" value={name} onChange={(event) => setName(event.target.value)} />
        <Field label="Unit (optional)" maxLength={20} autoComplete="off" value={unit} onChange={(event) => setUnit(event.target.value)} />
        <p className="in-note">When Messages is on, other members can find you by name, or by unit if you add it. They can see your profile and write to you.</p>
        {failed ? <p className="in-problem" role="alert">That didn’t go through. Try again in a moment.</p> : null}
        <Button type="submit" size="lg" shape="pill" block disabled={busy || !name.trim()}>Turn on Messages</Button>
      </form>
      <p className="in-aside"><Button variant="link" href="/">Not now</Button></p>
    </Invitation>
  );
}
