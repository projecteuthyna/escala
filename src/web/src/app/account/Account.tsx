'use client';

// The account: who is signed in, the pages that are theirs, and the ways out.

import { useState } from 'react';
import type { Me } from '../../api';
import { Avatar, Button, List, Row } from '../../../design/components/index.js';
import { hueOf } from '../../messages';
import { DeleteAccount } from '../../site/Account';

export function Account({ me }: { me: Me }) {
  const [deleting, setDeleting] = useState(false);
  const name = me.name || me.email || 'Signed in';
  const theirs = me.member || me.admin;
  return (
    <main className="account-page">
      <header className="account-who">
        <Avatar name={name} hue={me.id ? hueOf(me.id) : 'b'} size="lg" />
        <div>
          <h1>{name}</h1>
          {me.email && me.email !== name ? <p>{me.email}</p> : null}
        </div>
      </header>
      {theirs ? (
        <List card>
          {me.member ? <Row title="Invite a neighbor" line="Your invitation, ready to send" go href="/invite" /> : null}
          {me.member ? <Row title="Profile" line="Messages on or off, and what neighbors see of you" go href="/profile" /> : null}
          {me.admin ? <Row title="Admin" line="How the site is doing, the people, invitations and surveys" go href="/admin" /> : null}
        </List>
      ) : null}
      <div className="account-out">
        <form method="post" action="/signout">
          <Button type="submit" variant="secondary">Sign out</Button>
        </form>
        <Button variant="quiet" className="account-delete" onClick={() => setDeleting(true)}>Delete my account</Button>
      </div>
      <DeleteAccount open={deleting} onClose={() => setDeleting(false)} />
    </main>
  );
}
