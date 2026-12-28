import Link from 'next/link';
import { Button } from '../../../design/components/index.js';
import { Scrollwork } from '../../site/Page';

/** What to say to someone whose sign-in didn't finish. `again` begins it again. */
export function Unfinished({ again }: { again: string }) {
  return (
    <main className="welcome">
      <Scrollwork at="top" />
      <div className="welcome-text">
        <h1>Sign-in didn’t finish.</h1>
        <p>This can happen when it’s canceled, left for a while, or started in a different browser.</p>
        <Button size="lg" shape="pill" href={again}>Try again</Button>
        <p className="welcome-after"><Link href="/" prefetch={false}>Go to the home page.</Link></p>
      </div>
      <Scrollwork at="bottom" />
    </main>
  );
}
