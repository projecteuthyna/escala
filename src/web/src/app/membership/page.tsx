import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { readKept, whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';
import { Membership } from './Membership';

export const metadata: Metadata = { title: 'Membership · Inside Escala' };

// For whoever keeps the membership. Anyone else signed in finds nothing
// here, and someone not signed in is asked to.
export default async function MembershipPage() {
  const me = await whoIsHere();
  if (!me) redirect('/signin?return=%2Fmembership');
  if (!me.membership) notFound();
  return (
    <Page me={me}>
      <Membership arrived={await readKept()} />
    </Page>
  );
}
