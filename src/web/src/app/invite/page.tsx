import type { Metadata } from 'next';
import { readSignUpLink } from '../../server/api';
import { INVITE, forMembers } from '../../site/members';
import { Invite } from './Invite';

export const metadata: Metadata = { title: 'Invite a neighbor · Inside Escala' };

// A member's own invitation, to send to neighbors however they like.
export default async function InvitePage() {
  return forMembers('/invite', INVITE, async () => <Invite arrived={await readSignUpLink()} />);
}
