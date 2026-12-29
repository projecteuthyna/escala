'use client';

// Checks an invitation, given as its link or its code, then goes on as the invitation's link does.

import { useRouter } from 'next/navigation';
import { type FormEvent, useState } from 'react';
import { Button, Field } from '../../../design/components/index.js';
import { read } from '../../api';
import { BY_INVITATION, type Standing, codeIn, joinPath, refused, signInPath, signUpPath } from '../../membership';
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
  const code = codeIn(typed);

  async function enter(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (busy || !code) return;
    setBusy(true);
    setProblem('');
    const answer = await read<Standing>(`/api/invitations/${code}`);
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
      <p className="in-line">{BY_INVITATION}</p>
      <form className="in-form" onSubmit={(event) => void enter(event)}>
        <Field label="Invitation link or code" autoComplete="off" autoCapitalize="none" spellCheck={false} value={typed}
          onChange={(event) => { setTyped(event.target.value); setProblem(''); }} />
        {problem ? <p className="in-problem" role="alert">{problem}</p> : null}
        <Button type="submit" size="lg" shape="pill" block disabled={busy || !code}>Continue</Button>
      </form>
      {signedIn ? null : <HaveAnAccount href={signInPath(to)} />}
    </>
  );
}
