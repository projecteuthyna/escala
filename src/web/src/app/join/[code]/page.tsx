import type { Metadata } from 'next';
import { cache } from 'react';
import { notFound, redirect } from 'next/navigation';
import { WHY_JOIN, invitedBy, joinPath, pageToGoTo, signInPath, signUpPath } from '../../../membership';
import { readInvitation, readMembership, whoIsHere } from '../../../server/api';
import { HaveAnAccount, Invitation } from '../../../site/Invitation';
import { Button } from '../../../../design/components/index.js';
import { Join } from './Join';

interface Props { params: Promise<{ code: string }>; searchParams: Promise<{ to?: string | string[] }> }

/** Asked once, though the page and what an app shows of its link both want it. */
const invitationFor = cache(readInvitation);

// What an app shows where someone sends the link, beside the picture in this
// folder: the same words the page opens with. Apps keep what they fetched, so
// a name that is turned off later may still be on links already sent.
export async function generateMetadata({ params }: Pick<Props, 'params'>): Promise<Metadata> {
  const invitation = await invitationFor((await params).code);
  const good = invitation?.standing === 'good';
  const title = good ? invitedBy(invitation.by) : 'Inside Escala';
  const description = good ? WHY_JOIN : undefined;
  return {
    title: 'You’re invited · Inside Escala', description, robots: { index: false },
    openGraph: { type: 'website', siteName: 'Inside Escala', title, description },
    twitter: { card: 'summary_large_image', title, description },
  };
}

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
  const invitation = await invitationFor(code);
  const standing = invitation?.standing;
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
      <h1>{invitedBy(invitation?.by)}</h1>
      <p className="in-line">{WHY_JOIN}</p>
      <Button size="lg" shape="pill" block href={signUpPath(back)}>Create an account</Button>
      <HaveAnAccount href={signInPath(back)} />
    </Invitation>
  );
}
