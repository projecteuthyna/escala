'use client';

// One's own profile: what neighbors see, on the page they see it on, with its
// lines open to be typed on, and whether neighbors see it at all.

import { useRouter } from 'next/navigation';
import { type FormEvent, type ReactNode, useState } from 'react';
import { send } from '../api';
import { IconMail, IconPhone } from '../../design/components/Icons.jsx';
import { Button, Switch } from '../../design/components/index.js';
import type { Profile } from '../membership';
import { Cover, DoorGlyph, ProfileTop } from './Profile';

type Line = 'name' | 'about' | 'unit' | 'email' | 'phone';
type Words = Record<Line, string>;

const LINES: Record<Line, { label: string; holder: string; longest: number; type?: string; fill: string; className?: string }> = {
  name: { label: 'Name', holder: 'Your name', longest: 80, fill: 'name', className: 'pf-name' },
  about: { label: 'About you', holder: 'A line about you', longest: 80, fill: 'off', className: 'pf-line' },
  unit: { label: 'Unit', holder: 'Unit number', longest: 20, fill: 'off' },
  email: { label: 'Email', holder: 'Email', longest: 254, type: 'email', fill: 'email' },
  phone: { label: 'Phone', holder: 'Phone', longest: 30, type: 'tel', fill: 'tel' },
};
const wordsOf = ({ name, about, unit, email, phone }: Profile): Words => ({ name, about, unit, email, phone });

export function ProfileForm({ arrived, messages }: { arrived: Profile; messages: boolean }) {
  const router = useRouter();
  const [kept, setKept] = useState(wordsOf(arrived));
  const [words, setWords] = useState(kept);
  // The line someone pressed to begin, which is where the typing starts.
  const [editing, setEditing] = useState<Line | null>(null);
  const [problem, setProblem] = useState('');
  const [busy, setBusy] = useState(false);
  const [on, setOn] = useState(messages);
  const [turning, setTurning] = useState(false);
  const [stuck, setStuck] = useState(false);

  function edit(line: Line): void {
    setWords(kept);
    setProblem('');
    setEditing(line);
  }
  async function turn(next: boolean): Promise<void> {
    if (turning) return;
    setTurning(true);
    setStuck(false);
    const status = await send('/api/membership/messages', { on: next });
    setTurning(false);
    if (status !== null) return setStuck(true);
    setOn(next);
    router.refresh();
  }
  async function keep(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (busy || !words.name.trim()) return;
    setBusy(true);
    setProblem('');
    const status = await send('/api/membership/profile', words);
    setBusy(false);
    if (status !== null) {
      setProblem(status === 400 ? 'Check the email address and try again.' : 'Your changes weren’t saved. Try again in a moment.');
      return;
    }
    const now = Object.fromEntries(Object.entries(words).map(([line, text]) => [line, text.trim()])) as Words;
    now.unit = now.unit.replace(/^(unit\b|apt\b\.?|#)\s*(?=\S)/i, '');
    setKept(now);
    setEditing(null);
    // The frame follows what was kept.
    router.refresh();
  }

  const input = (line: Line): ReactNode => {
    const { label, holder, longest, type = 'text', fill, className } = LINES[line];
    return (
      <input
        type={type} className={className} aria-label={label} placeholder={holder} maxLength={longest} autoComplete={fill}
        required={line === 'name'} autoFocus={editing === line}
        value={words[line]} onChange={(event) => { setWords({ ...words, [line]: event.target.value }); setProblem(''); }}
      />
    );
  };
  const add = (line: Line, ask: string): ReactNode => <button type="button" className="pf-add" onClick={() => edit(line)}>{ask}</button>;
  const fact = (line: Line, icon: ReactNode, ask: string, before = ''): ReactNode => (
    <li>{icon}{editing ? input(line) : kept[line] ? <span>{before}{kept[line]}</span> : add(line, ask)}</li>
  );

  return (
    <main className="pf">
      <Cover />
      <form className="pf-in" onSubmit={(event) => void keep(event)}>
        <ProfileTop id={arrived.id} name={(editing ? words.name.trim() : '') || kept.name}>
          {editing ? (
            <>
              <Button key="cancel" variant="quiet" disabled={busy} onClick={() => setEditing(null)}>Cancel</Button>
              <Button key="save" type="submit" disabled={busy || !words.name.trim()}>Save</Button>
            </>
          ) : <Button key="edit" variant="secondary" onClick={() => edit('name')}>Edit profile</Button>}
        </ProfileTop>
        {editing ? <>{input('name')}{input('about')}</> : (
          <>
            <h1>{kept.name}</h1>
            <p className="pf-about">{kept.about || add('about', 'Add a line about you')}</p>
          </>
        )}
        <Switch className="pf-messages" label="Messages" checked={on} onChange={(next) => void turn(next)}
          line={on
            ? 'Neighbors can find you, see your profile and write to you.'
            : 'Neighbors can’t find you, see your profile or write to you. Your rooms and conversations are kept for when you turn it on.'} />
        {stuck ? <p className="box-failed" role="alert">That didn’t go through. Try again in a moment.</p> : null}
        <ul className="pf-facts">
          {fact('unit', <DoorGlyph />, 'Add your unit', 'Unit ')}
          {fact('email', <IconMail size={22} />, 'Add an email')}
          {fact('phone', <IconPhone size={22} />, 'Add a phone number')}
        </ul>
        {problem ? <p className="box-failed" role="alert">{problem}</p> : null}
      </form>
    </main>
  );
}
