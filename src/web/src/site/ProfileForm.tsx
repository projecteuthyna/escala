'use client';

// One's own profile: what neighbors see, on the page they see it on, with its
// lines open to be typed on. The first time in it is already open, and is the
// last step before Messages.

import { useRouter } from 'next/navigation';
import { type FormEvent, type ReactNode, useState } from 'react';
import { send } from '../api';
import { IconMail, IconPhone } from '../../design/components/Icons.jsx';
import { Button } from '../../design/components/index.js';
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

export function ProfileForm({ arrived, first = false }: { arrived: Profile; first?: boolean }) {
  const router = useRouter();
  const [kept, setKept] = useState(wordsOf(arrived));
  const [words, setWords] = useState(kept);
  // The line someone pressed to begin, which is where the typing starts.
  const [editing, setEditing] = useState<Line | null>(first ? 'name' : null);
  const [problem, setProblem] = useState('');
  const [busy, setBusy] = useState(false);

  function edit(line: Line): void {
    setWords(kept);
    setProblem('');
    setEditing(line);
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
    if (first) router.push('/messages');
    else {
      const now = Object.fromEntries(Object.entries(words).map(([line, text]) => [line, text.trim()])) as Words;
      now.unit = now.unit.replace(/^(unit\b|apt\b\.?|#)\s*(?=\S)/i, '');
      setKept(now);
      setEditing(null);
    }
    // The frame, and the page this was a step toward, follow what was kept.
    router.refresh();
  }

  const input = (line: Line): ReactNode => {
    const { label, holder, longest, type = 'text', fill, className } = LINES[line];
    return (
      <input
        type={type} className={className} aria-label={label} placeholder={holder} maxLength={longest} autoComplete={fill}
        required={line === 'name'} autoFocus={!first && editing === line}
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
      {first ? <div className="pf-welcome"><h1>You’re in</h1><p>This is how neighbors will see you.</p></div> : null}
      <Cover />
      <form className="pf-in" onSubmit={(event) => void keep(event)}>
        <ProfileTop id={arrived.id} name={(editing ? words.name.trim() : '') || kept.name}>
          {first ? null : editing ? (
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
        <ul className="pf-facts">
          {fact('unit', <DoorGlyph />, 'Add your unit', 'Unit ')}
          {fact('email', <IconMail size={22} />, 'Add an email')}
          {fact('phone', <IconPhone size={22} />, 'Add a phone number')}
        </ul>
        {problem ? <p className="box-failed" role="alert">{problem}</p> : null}
        {first ? <Button className="pf-go" type="submit" size="lg" block disabled={busy || !words.name.trim()}>Continue to Messages</Button> : null}
      </form>
    </main>
  );
}
