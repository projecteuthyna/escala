import Link from 'next/link';
import { Page, Scrollwork } from '../site/Page';

export default function NotFound() {
  return (
    <Page plain>
      <main className="welcome">
        <Scrollwork at="top" />
        <div className="welcome-text">
          <h1>There’s nothing at this address.</h1>
          <p><Link href="/" prefetch={false}>Go to the home page.</Link></p>
        </div>
        <Scrollwork at="bottom" />
      </main>
    </Page>
  );
}
