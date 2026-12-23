'use client';

// What a member keeps about themselves: their name, and what the directory
// shows of them, beside how it looks to a neighbor. The first time in, it is
// the last step of becoming a member.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { send } from '../api';
import { Button, Field, Options, Person } from '../../design/components/index.js';
import type { Profile } from '../membership';
import { hueOf, initials } from '../messages';

export function ProfileForm({ arrived, first = false }: { arrived: Profile; first?: boolean }) {
  const router = useRouter();
  const [name, setName] = useState(arrived.name);
  const [listed, setListed] = useState(arrived.listed);
  const [unit, setUnit] = useState(arrived.unit);
  const [email, setEmail] = useState(arrived.email);
  const [phone, setPhone] = useState(arrived.phone);
  const [about, setAbout] = useState(arrived.about);
  const [status, setStatus] = useState<'' | 'saved' | 'failed' | 'refused'>('');
  const [busy, setBusy] = useState(false);
  const changed = (set: (value: string) => void) => (event: { target: { value: string } }): void => {
    set(event.target.value);
    setStatus('');
  };

  async function keep(event: FormEvent): Promise<void> {
    event.preventDefault();
    setBusy(true);
    const problem = await send('/api/membership/profile', { name, listed, unit, email, phone, about });
    setBusy(false);
    setStatus(problem === null ? 'saved' : problem === 400 ? 'refused' : 'failed');
    // The masthead, and the page this was a step toward, follow what was kept.
    if (problem === null) router.refresh();
  }

  const shownName = name.trim() || arrived.name;
  const hue = hueOf(arrived.id);

  return (
    <main className="profile-page">
      <form onSubmit={(event) => void keep(event)}>
        <h1 className="sv-display">{first ? 'You’re in' : 'Profile'}</h1>
        {first ? <p className="sv-prose">Choose what your neighbors can see about you. You can change this anytime from Profile, under your name.</p> : null}

        <Field label="Name" required maxLength={80} autoComplete="name" value={name} onChange={changed(setName)} />

        <section aria-labelledby="profile-directory">
          <h2 id="profile-directory">The directory</h2>
          <Options
            aria-labelledby="profile-directory" defaultValue={arrived.listed ? 'listed' : 'not'}
            options={[
              { value: 'not', label: 'Not listed', line: 'Neighbors see your name only on your messages.' },
              { value: 'listed', label: 'Listed', line: 'Neighbors can look you up by name.' },
            ]}
            onChange={(value) => { setListed(value === 'listed'); setStatus(''); }}
          />
          {listed ? (
            <>
              <Field label="Unit" hint="Optional" className="profile-unit" maxLength={20} autoComplete="off" value={unit} onChange={changed(setUnit)} />
              <div>
                <p className="profile-label" id="profile-contact">Contact info</p>
                <div className="es-fields profile-contact" role="group" aria-labelledby="profile-contact">
                  <Field label="Email" type="email" maxLength={254} autoComplete="email" value={email} onChange={changed(setEmail)} />
                  <Field label="Phone" type="tel" maxLength={30} autoComplete="tel" value={phone} onChange={changed(setPhone)} />
                </div>
                <p className="es-field__hint">Optional</p>
              </div>
              <Field label="About you" hint="Optional" maxLength={80} autoComplete="off" placeholder="Walks Biscuit, the grey whippet" value={about} onChange={changed(setAbout)} />
            </>
          ) : null}
        </section>

        <div className="profile-save">
          <Button type="submit" size={first ? 'lg' : 'md'} disabled={busy || !name.trim()}>{first ? 'Save and continue' : 'Save'}</Button>
          {status === 'saved' ? <p className="profile-status" role="status">Saved.</p> : null}
          {status === 'refused' ? <p className="box-failed" role="alert">Check the email address and try again.</p> : null}
          {status === 'failed' ? <p className="box-failed" role="alert">Your changes weren’t saved. Try again in a moment.</p> : null}
        </div>
      </form>

      <aside className="profile-preview" aria-label="Preview">
        <p className="es-eyebrow">In the directory</p>
        <div className="profile-card">
          {listed
            ? <Person name={shownName} hue={hue} line={about.trim()} unit={unit.trim()} contact={[email.trim(), phone.trim()]} />
            : <p className="profile-unlisted">You’re not listed.</p>}
        </div>
        <p className="es-eyebrow">In Messages</p>
        <div className="profile-card">
          <div className="msg-grp">
            <span aria-hidden="true" className={`msg-av msg-av--sm msg-av-${hue}`}>{initials(shownName)}</span>
            <div className="msg-col"><p className="msg-from">{shownName}</p><p className="msg-b">Is the roof deck open again?</p></div>
          </div>
        </div>
        <p className="es-field__hint">Your name is always shown on your messages.</p>
      </aside>
    </main>
  );
}
