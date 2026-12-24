import type { Metadata } from 'next';
import { redirect } from 'next/navigation';
import { whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';
import { Account } from './Account';

export const metadata: Metadata = { title: 'Account · Inside Escala' };

// Whoever is signed in: who they are here, what is theirs to open, and the
// ways out. Someone not signed in is asked to.
export default async function AccountPage() {
  const me = await whoIsHere();
  if (!me) redirect('/signin?return=%2Faccount');
  return (
    <Page me={me}>
      <Account me={me} />
    </Page>
  );
}
