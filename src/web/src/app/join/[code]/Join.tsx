'use client';

// Enters the code from an invitation's link for someone signed in, then goes
// on to Messages, which first asks what neighbors may see of them.

import { useRouter } from 'next/navigation';
import { useCallback, useEffect, useRef, useState } from 'react';
import { send } from '../../../api';
import { refused } from '../../../membership';
import { Scrollwork } from '../../../site/Page';
import { Button } from '../../../../design/components/index.js';

export function Join({ code }: { code: string }) {
  const router = useRouter();
  const [problem, setProblem] = useState<number | null>(null);
  const begun = useRef(false);

  const enter = useCallback(async (): Promise<void> => {
    setProblem(null);
    const status = await send('/api/membership/invitation', { code });
    // 409 is someone who is in already.
    if (status === null || status === 409) return router.replace('/messages');
    setProblem(status);
  }, [code, router]);

  useEffect(() => {
    if (begun.current) return;
    begun.current = true;
    void enter();
  }, [enter]);

  const settled = problem !== null && [400, 403, 410, 429].includes(problem);
  return (
    <main className="welcome door">
      <Scrollwork at="top" />
      <div className="welcome-text">
        {problem === null ? <h1 role="status">Letting you in…</h1> : <h1 role="alert">{refused(problem)}</h1>}
        {problem !== null && !settled ? <Button size="lg" onClick={() => void enter()}>Try again</Button> : null}
      </div>
      <Scrollwork at="bottom" />
    </main>
  );
}
