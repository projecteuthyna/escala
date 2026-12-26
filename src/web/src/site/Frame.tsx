'use client';

// The frame around the site's apps: the design system's Shell, with the apps
// there are and whoever is here. A new app is one more entry in APPS.

import { usePathname } from 'next/navigation';
import type { ReactElement, ReactNode } from 'react';
import type { Me } from '../api';
import { Badge, Button, Shell, ShellAccount, ShellApp } from '../../design/components/index.js';
import { IconLandmark, IconListChecks, IconMessageCircle, IconUsers } from '../../design/components/Icons.jsx';
import { hueOf } from '../messages';
import { useMe } from './Account';
import { useUnread } from './unread';

/** An app, and the addresses that are part of it besides its own. */
const APPS: ReadonlyArray<{ href: string; name: string; icon: ReactElement; also?: readonly string[] }> = [
  { href: '/messages', name: 'Messages', icon: <IconMessageCircle />, also: ['/neighbors'] },
  { href: '/directory', name: 'Directory', icon: <IconUsers /> },
  { href: '/governance', name: 'Governance', icon: <IconLandmark /> },
  { href: '/', name: 'Polls', icon: <IconListChecks />, also: ['/surveys', '/results'] },
];
/** The account's own pages. */
const ACCOUNT = ['/account', '/profile', '/membership'];

/** Whether a page is a place, or under it. */
const within = (path: string, href: string): boolean => (href === '/' ? path === '/' : path === href || path.startsWith(`${href}/`));

export function Frame({ me: arrived, children }: { me: Me | null; children: ReactNode }) {
  const me = useMe(arrived);
  const path = usePathname();
  const unread = useUnread(me?.member === true);
  // Signing in ends on the page it began on.
  const signIn = path === '/' ? '/signin' : `/signin?return=${encodeURIComponent(path)}`;
  return (
    <Shell
      mark={<img src="/assets/brand/wordmark-small-reverse.svg" alt="Inside Escala" width={102} height={34} />}
      apps={APPS.map((app) => (
        <ShellApp key={app.href} href={app.href} icon={app.icon} label={app.name}
          badge={app.href === '/messages' && unread > 0 ? <Badge label={`${unread} new`}>{unread > 99 ? '99+' : unread}</Badge> : null}
          current={[app.href, ...(app.also ?? [])].some((href) => within(path, href))} />
      ))}
      account={me
        ? <ShellAccount href="/account" name={me.name || me.email || 'Signed in'} hue={me.id ? hueOf(me.id) : 'b'} current={ACCOUNT.some((href) => within(path, href))} />
        : <Button size="sm" block href={signIn}>Sign in</Button>}
    >
      {children}
    </Shell>
  );
}
