'use client';

import Link from 'next/link';
import { personHref } from '../../../../admin';
import { Button } from '../../../../../design/components/index.js';

/** What stays on the screen when the letter goes to the printer. */
export function Print({ id }: { id: string }) {
  return (
    <div className="letter-bar">
      <Link href={personHref(id)} prefetch={false}>Back</Link>
      <Button onClick={() => window.print()}>Print</Button>
    </div>
  );
}
