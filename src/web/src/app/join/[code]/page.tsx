import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { joinPath, pageToGoTo, signInPath, signUpPath } from '../../../membership';
import { readInvitation, readMembership, whoIsHere } from '../../../server/api';
import { HaveAnAccount, Invitation } from '../../../site/Invitation';
import { Button } from '../../../../design/components/index.js';
import { Join } from './Join';

export const metadata: Metadata = { title: 'You’re invited · Inside Escala', robots: { index: false } };

interface Props { params: Promise<{ code: string }>; searchParams: Promise<{ to?: string | string[] }> }

// Where an invitation's link leads. Nearly everyone here is new, so making an
// account is the button; either way they come back here, and someone signed in
// has the code entered for them and goes on. An invitation that is over says
// so before anyone signs up.
export default async function JoinPage({ params, searchParams }: Props) {
  const [{ code }, asked] = await Promise.all([params, searchParams]);
  const to = pageToGoTo(asked.to);
  const me = await whoIsHere();
  if (me) {
    const mine = await readMembership();
    if (!mine) notFound();
    if (mine.state === 'member') redirect(to);
  }
  const standing = await readInvitation(code);
  if (standing === 'over' || standing === 'none') {
    return (
      <Invitation>
        <h1>{standing === 'over' ? 'This invitation can’t be used anymore.' : 'This invitation link isn’t right.'}</h1>
        {standing === 'none' ? <p className="in-line">Check that you have the whole link.</p> : null}
        {/* Someone who came in by a link that is since used up may follow it again. */}
        {me ? null : <HaveAnAccount href={signInPath(to)} />}
      </Invitation>
    );
  }
  if (me) return <Invitation><Join code={code} to={to} /></Invitation>;
  const back = joinPath(code, to);
  return (
    <Invitation>
      <h1>You’re invited to Inside Escala.</h1>
      <p className="in-line">Talk with your neighbors, and keep up with the Board.</p>
      <Button size="lg" shape="pill" block href={signUpPath(back)}>Create an account</Button>
      <HaveAnAccount href={signInPath(back)} />
    </Invitation>
  );
}
