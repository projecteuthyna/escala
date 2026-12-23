'use client';

import Link from 'next/link';
import { Button } from '../../../../../design/components/index.js';

/** What stays on the screen when the letter goes to the printer. */
export function Print() {
  return (
    <div className="letter-bar">
      <Link href="/membership" prefetch={false}>Back to Membership</Link>
      <Button onClick={() => window.print()}>Print</Button>
    </div>
  );
}
