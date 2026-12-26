import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { joinPath } from '../../../membership';
import { readInvitation, readMembership, whoIsHere } from '../../../server/api';
import { Page, Scrollwork } from '../../../site/Page';
import { Button } from '../../../../design/components/index.js';
import { Join } from './Join';

export const metadata: Metadata = { title: 'You’re invited · Inside Escala', robots: { index: false } };

// Where an invitation's link leads. Someone not signed in is asked to, and
// comes back here; someone signed in has the code entered for them and goes
// on to Messages. An invitation that is over says so before anyone signs up.
export default async function JoinPage({ params }: { params: Promise<{ code: string }> }) {
  const { code } = await params;
  const me = await whoIsHere();
  if (me) {
    const mine = await readMembership();
    if (!mine) notFound();
    if (mine.state === 'member') redirect('/messages');
  }
  const standing = await readInvitation(code);
  const over = standing === 'over' || standing === 'none';
  if (me && !over) return <Page me={me}><Join code={code} /></Page>;

  // Someone who came in by a link that is since used up may follow it again.
  const signIn = `/signin?return=${encodeURIComponent(over ? '/messages' : joinPath(code))}`;
  return (
    <Page me={me}>
      <main className="welcome door">
        <Scrollwork at="top" />
        <div className="welcome-text">
          {over ? (
            <>
              <h1>{standing === 'over' ? 'This invitation can’t be used anymore.' : 'This invitation link isn’t right.'}</h1>
              {standing === 'none' ? <p>Check that you have the whole link.</p> : null}
              {me ? null : <p className="door-aside">Already joined? <Button variant="link" href={signIn}>Sign in</Button></p>}
            </>
          ) : (
            <>
              <h1>You’re invited to Inside Escala.</h1>
              <p>Talk with your neighbors at Escala.</p>
              <Button size="lg" href={signIn}>Sign in</Button>
              <p className="door-aside">New here? <Button variant="link" href={signIn}>Create an account</Button></p>
            </>
          )}
        </div>
        <Scrollwork at="bottom" />
      </main>
    </Page>
  );
}
