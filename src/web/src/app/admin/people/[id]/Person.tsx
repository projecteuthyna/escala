'use client';

// One person: the account Entra keeps beside the membership the site keeps,
// and what can be done about whether they are in.

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useState } from 'react';
import { type Membership, PEOPLE, type Person, type Read, SIGNS_IN_WITH, emailOf, nameOf, outOfStep, standingOf } from '../../../../admin';
import { send } from '../../../../api';
import { type Asking, type Waiting, spaced } from '../../../../membership';
import { hueOf } from '../../../../messages';
import { Avatar, Button, Facts } from '../../../../../design/components/index.js';
import { Confirm } from '../../../../site/Confirm';
import { OutstandingCode, Request } from './Request';

const full = (at?: string): string =>
  at ? new Date(at).toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric', timeZone: 'America/Los_Angeles' }) : '';

const CLOSED = { '': 'Closed', 'no-email': 'Sent back: no email on BuildingLink', declined: 'Declined', ended: 'Ended' };

function cameIn({ way, invitation, invitedBy }: Membership): string {
  if (way === 'invitation') return `Invitation ${spaced(invitation)}${invitedBy ? `, from ${invitedBy}` : ''}`;
  return way === 'added' ? 'Added by an admin' : way === 'email' ? 'Asked, by email' : 'Asked, for a code at the front desk';
}

export function PersonView({ person, directory, asking, waiting }: { person: Person; directory: Read; asking?: Asking; waiting?: Waiting }) {
  const router = useRouter();
  const [sure, setSure] = useState<'add' | 'end' | null>(null);
  const [failed, setFailed] = useState(false);
  const { id, account, membership } = person;
  const name = nameOf(person);
  const standing = standingOf(person);
  const wrong = outOfStep(person, directory);

  /** Changes something about their request, then reads the page again. */
  async function act(path: string, body?: unknown, ask?: string): Promise<void> {
    if (ask && !window.confirm(ask)) return;
    const problem = await send(`/api/membership/kept/${path}`, body ?? {});
    setFailed(problem !== null);
    router.refresh();
  }
  async function change(path: string): Promise<boolean> {
    if ((await send(path, {})) !== null) return false;
    setSure(null);
    router.refresh();
    return true;
  }

  return (
    <main className="adm">
      <p className="results-back"><Link href={PEOPLE} prefetch={false}>Everyone</Link></p>
      <header className="account-who">
        <Avatar name={name} hue={hueOf(id)} size="lg" />
        <div>
          <h2 className="adm-name">{name}</h2>
          {emailOf(person) && emailOf(person) !== name ? <p>{emailOf(person)}</p> : null}
        </div>
      </header>
      {wrong ? <p className="adm-note">{wrong}</p> : null}
      {failed ? <p className="confirm-error" role="alert">That didn’t go through. Try again in a moment.</p> : null}

      {asking ? <Request asked={asking} act={act} onLetter={async () => {
        if ((await send(`/api/membership/kept/${id}/code`, { to: '' })) === null) router.push(`/admin/letter/${id}`);
        else setFailed(true);
      }} /> : null}
      {waiting ? <OutstandingCode waiting={waiting} act={act} /> : null}

      <div className="adm-two">
        <section aria-labelledby="adm-here">
          <h3 className="adm-head" id="adm-here">On Inside Escala</h3>
          {standing === 'member' && membership ? (
            <Facts facts={[
              { label: 'Standing', value: 'Member' },
              { label: 'Goes by', value: membership.name },
              { label: 'Unit', value: membership.unit || 'Not given' },
              { label: 'Member since', value: full(membership.memberAt) },
              { label: 'Came in by', value: cameIn(membership) },
              { label: 'Messages', value: membership.messages ? 'On' : 'Off, so neighbors can’t find them' },
              ...(membership.messages ? [{ label: 'Profile', value: <Link href={`/neighbors/${id}`} prefetch={false}>See what neighbors see</Link> }] : []),
            ]} />
          ) : (
            <Facts facts={[
              { label: 'Standing', value: membership?.state === 'closed' ? `${CLOSED[membership.note]}, ${full(membership.closedAt)}` : standing === 'waiting' ? 'Asking to join' : 'Not a member' },
            ]} />
          )}
          <div className="adm-acts">
            {standing === 'member'
              ? <Button variant="danger" onClick={() => setSure('end')}>End membership</Button>
              : account ? <Button onClick={() => setSure('add')}>Make a member</Button> : null}
          </div>
        </section>

        <section aria-labelledby="adm-entra">
          <h3 className="adm-head" id="adm-entra">Account in Entra</h3>
          {account ? (
            <Facts facts={[
              { label: 'Name', value: account.name || 'None' },
              { label: 'Email', value: account.email || 'None' },
              { label: 'Signs in with', value: SIGNS_IN_WITH[account.signsInWith] },
              { label: 'Account since', value: full(account.createdAt) || 'Not known' },
              { label: 'Last signed in', value: full(account.lastSignInAt) || 'Not known' },
              { label: 'Agreed to Terms', value: account.agreed === undefined ? 'Not asked: signed up before the checkbox' : account.agreed ? 'Yes, when they signed up' : 'No' },
              { label: 'Can sign in', value: account.enabled ? 'Yes' : 'No, turned off in Entra' },
              { label: 'Admin', value: account.admin ? 'Yes. Given in Entra' : 'No' },
              { label: 'Account ID', value: <span className="adm-id">{id}</span> },
            ]} />
          ) : (
            <p className="adm-quiet">
              {directory === 'refused' ? 'The site isn’t allowed to read the accounts in Entra yet.' : directory === 'down' ? 'Entra didn’t answer.' : 'There isn’t one.'}
            </p>
          )}
        </section>
      </div>

      <Confirm open={sure === 'add'} title={`Make ${name} a member?`} keep="Not now" act="Make a member" tone="primary"
        failure="That didn’t go through. Try again in a moment." onAct={() => change(`/api/admin/people/${id}/add`)} onClose={() => setSure(null)}>
        <p>They can see what members see right away. Neighbors can find them once they turn on Messages. The site doesn’t tell them.</p>
      </Confirm>
      <Confirm open={sure === 'end'} title={`End ${name}’s membership?`} keep="Keep it" act="End membership"
        failure="That didn’t go through. Try again in a moment." onAct={() => change(`/api/membership/kept/${id}/end`)} onClose={() => setSure(null)}>
        <p>Their profile is deleted and the links they passed on stop working. What they wrote in Messages stays.</p>
        <p>They keep their account, and an invitation would let them back in.</p>
      </Confirm>
    </main>
  );
}
