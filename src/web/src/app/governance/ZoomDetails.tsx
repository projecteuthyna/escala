'use client';

// For whoever keeps the meetings: putting in how to join one on Zoom, or changing it.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { Button, Field } from '../../../design/components/index.js';
import { send } from '../../api';
import { type Zoom, meetingHref } from '../../meetings';

const NONE: Zoom = { link: '', number: '', passcode: '', phone: '' };

export function ZoomDetails({ date, zoom }: { date: string; zoom: Zoom | null }) {
  const router = useRouter();
  const [words, setWords] = useState<Zoom | null>(null);
  const [later, setLater] = useState(false);
  const [problem, setProblem] = useState('');
  const [busy, setBusy] = useState(false);

  if (!words) return <Button className="meet-change" variant="link" onClick={() => setWords(zoom ?? NONE)}>{zoom ? 'Change the Zoom details' : 'Add the Zoom details'}</Button>;

  const line = (label: string, name: keyof Zoom, hint?: string) => (
    <Field label={label} hint={hint} autoComplete="off" maxLength={name === 'link' ? 500 : 40} value={words[name]}
      onChange={(event) => { setWords({ ...words, [name]: event.target.value }); setProblem(''); }} />
  );

  async function keep(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setProblem('');
    const status = await send(`/api${meetingHref(date)}/zoom`, { ...words, later });
    setBusy(false);
    if (status === null) {
      setWords(null);
      setLater(false);
      router.refresh();
    } else setProblem(status === 400 ? 'That isn’t a Zoom link. It starts with https:// and has zoom.us in it.' : 'That wasn’t saved. Try again in a moment.');
  }

  return (
    <form className="meet-form" aria-label="Zoom details" onSubmit={(event) => void keep(event)}>
      {line('Zoom link', 'link', zoom ? 'Clear it to take the details down.' : undefined)}
      {line('Meeting ID', 'number')}
      {line('Passcode', 'passcode')}
      {line('Phone number', 'phone')}
      <label className="meet-later"><input type="checkbox" checked={later} onChange={(event) => setLater(event.target.checked)} /> The same for every later meeting</label>
      {problem ? <p className="in-problem" role="alert">{problem}</p> : null}
      <div className="meet-acts">
        <Button type="submit" disabled={busy || (!zoom && !words.link.trim())}>Save</Button>
        <Button variant="quiet" onClick={() => { setWords(null); setProblem(''); }}>Cancel</Button>
      </div>
    </form>
  );
}
