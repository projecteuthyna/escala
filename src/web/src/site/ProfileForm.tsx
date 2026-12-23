'use client';

// What a member keeps about themselves: their name, and what the directory
// shows of them. The first time in, it is the last step of becoming a member.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { send } from '../api';
import { Button, Options } from '../../design/components/index.js';
import type { Profile } from '../membership';

export function ProfileForm({ arrived, first = false }: { arrived: Profile; first?: boolean }) {
  const router = useRouter();
  const [name, setName] = useState(arrived.name);
  const [listed, setListed] = useState(arrived.listed);
  const [unit, setUnit] = useState(arrived.unit);
  const [email, setEmail] = useState(arrived.email);
  const [status, setStatus] = useState<'' | 'saved' | 'failed' | 'refused'>('');
  const [busy, setBusy] = useState(false);
  const changed = (set: (value: string) => void) => (event: { target: { value: string } }): void => {
    set(event.target.value);
    setStatus('');
  };

  async function keep(event: FormEvent): Promise<void> {
    event.preventDefault();
    setBusy(true);
    const problem = await send('/api/membership/profile', { name, listed, unit, email });
    setBusy(false);
    setStatus(problem === null ? 'saved' : problem === 400 ? 'refused' : 'failed');
    // The masthead, and the page this was a step toward, follow what was kept.
    if (problem === null) router.refresh();
  }

  return (
    <main className="profile-page">
      <h1 className="sv-display">{first ? 'You’re in' : 'Profile'}</h1>
      {first ? <p className="sv-prose">Choose what your neighbors can see about you. You can change this anytime from Profile, under your name.</p> : null}
      <form onSubmit={(event) => void keep(event)}>
        <div className="field">
          <label htmlFor="profile-name">Name</label>
          <input id="profile-name" className="field-input" type="text" required maxLength={80} autoComplete="name" value={name} onChange={changed(setName)} />
          <p className="field-hint">Shown on your messages.</p>
        </div>

        <section aria-labelledby="profile-directory">
          <h2 className="es-eyebrow" id="profile-directory">Directory</h2>
          <Options
            aria-labelledby="profile-directory" defaultValue={arrived.listed ? 'listed' : 'not'}
            options={[{ value: 'not', label: 'Not listed' }, { value: 'listed', label: 'Listed, so neighbors can find you by name' }]}
            onChange={(value) => { setListed(value === 'listed'); setStatus(''); }}
          />
          <div className="field-row">
            <div className="field field--unit">
              <label htmlFor="profile-unit">Unit</label>
              <input id="profile-unit" className="field-input" type="text" maxLength={20} autoComplete="off" value={unit} onChange={changed(setUnit)} />
            </div>
            <div className="field">
              <label htmlFor="profile-email">Email</label>
              <input id="profile-email" className="field-input" type="email" maxLength={254} autoComplete="email" value={email} onChange={changed(setEmail)} />
            </div>
          </div>
          <p className="field-hint">Both are optional, and shown only if you’re listed.</p>
        </section>

        <div className="profile-save">
          <Button type="submit" disabled={busy || !name.trim()}>{first ? 'Save and continue' : 'Save'}</Button>
          {status === 'saved' ? <p className="profile-status" role="status">Saved.</p> : null}
          {status === 'refused' ? <p className="box-failed" role="alert">Check the email address and try again.</p> : null}
          {status === 'failed' ? <p className="box-failed" role="alert">Your changes weren’t saved. Try again in a moment.</p> : null}
        </div>
      </form>
    </main>
  );
}
