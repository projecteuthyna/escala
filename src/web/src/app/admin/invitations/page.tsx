import type { Metadata } from 'next';
import { INVITATIONS } from '../../../admin';
import { readKept } from '../../../server/api';
import { forAdmins } from '../../../site/Admin';
import { Invitations } from './Invitations';

export const metadata: Metadata = { title: 'Invitations · Admin · Inside Escala' };

export default async function InvitationsPage() {
  return forAdmins(INVITATIONS, INVITATIONS, async () => <Invitations arrived={(await readKept())?.invitations ?? null} />);
}
