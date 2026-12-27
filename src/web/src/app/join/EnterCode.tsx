'use client';

// Checks an invitation code, then goes on as the invitation's link does.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { Button, Field } from '../../../design/components/index.js';
import { read } from '../../api';
import { joinPath, refused, signInPath, signUpPath } from '../../membership';
import { HaveAnAccount } from '../../site/Invitation';

const STATUS = { good: null, over: 410, none: 400 } as const;

export function EnterCode({ to, signedIn, leave = (href) => window.location.assign(href) }: {
  to: string; signedIn: boolean;
  /** Goes to an address the .NET service answers. */
  leave?: (href: string) => void;
}) {
  const router = useRouter();
  const [typed, setTyped] = useState('');
  const [problem, setProblem] = useState('');
  const [busy, setBusy] = useState(false);
  // As a code is kept: without the spaces and dashes it may be written with.
  const code = typed.replace(/[^a-z0-9]/gi, '').toUpperCase();

  async function enter(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (busy || !code) return;
    setBusy(true);
    setProblem('');
    const answer = await read<{ standing: keyof typeof STATUS }>(`/api/invitations/${code}`);
    const status = answer ? STATUS[answer.standing] : 0;
    if (status === null) {
      const next = joinPath(code, to);
      return signedIn ? router.push(next) : leave(signUpPath(next));
    }
    setProblem(refused(status));
    setBusy(false);
  }

  return (
    <>
      <h1>Create an account.</h1>
      <form className="in-form" onSubmit={(event) => void enter(event)}>
        <Field code label="Invitation code" autoComplete="off" maxLength={12} value={typed}
          onChange={(event) => { setTyped(event.target.value); setProblem(''); }} />
        {problem ? <p className="in-problem" role="alert">{problem}</p> : null}
        <Button type="submit" size="lg" shape="pill" block disabled={busy || !code}>Continue</Button>
      </form>
      {signedIn ? null : <HaveAnAccount href={signInPath(to)} />}
    </>
  );
}
