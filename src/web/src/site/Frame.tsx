'use client';

// The frame around the site's apps: the design system's Shell, with the apps
// there are and whoever is here. A new app is one more entry in APPS.

import { usePathname } from 'next/navigation';
import type { ReactElement, ReactNode } from 'react';
import type { Me } from '../api';
import { Badge, Button, Shell, ShellAccount, ShellApp } from '../../design/components/index.js';
import { IconLandmark, IconMail, IconMessageCircle, IconNewspaper } from '../../design/components/Icons.jsx';
import { hueOf } from '../messages';
import { useMe } from './Account';
import { IconHouse } from './Icons';
import { useUnread } from './unread';

/** An app, and the addresses that are part of it besides its own. */
const APPS: ReadonlyArray<{ href: string; name: string; icon: ReactElement; also?: readonly string[] }> = [
  { href: '/news', name: 'News', icon: <IconNewspaper /> },
  { href: '/living-here', name: 'Living Here', icon: <IconHouse /> },
  { href: '/messages', name: 'Messages', icon: <IconMessageCircle />, also: ['/neighbors', '/rooms'] },
  { href: '/governance', name: 'Governance', icon: <IconLandmark /> },
];
/** The account's own pages. */
const ACCOUNT = ['/account', '/profile', '/admin'];

/** Whether a page is a place, or under it. */
const within = (path: string, href: string): boolean => path === href || path.startsWith(`${href}/`);

export function Frame({ me: arrived, children }: { me: Me | null; children: ReactNode }) {
  const me = useMe(arrived);
  const path = usePathname();
  const unread = useUnread(me?.messages === true);
  // A count where someone may be waiting for an answer. News only says there is some, and not to someone looking at it.
  const badges: Readonly<Record<string, ReactElement | null>> = {
    '/messages': unread > 0 ? <Badge label={`${unread} new`}>{unread > 99 ? '99+' : unread}</Badge> : null,
    '/news': me?.news && path !== '/news' ? <Badge label="new stories" /> : null,
  };
  // Signing in ends on the page it began on.
  const signIn = path === '/' ? '/signin' : `/signin?return=${encodeURIComponent(path)}`;
  return (
    <Shell
      mark={<img src="/assets/brand/wordmark-small-reverse.svg" alt="Inside Escala" width={102} height={34} />}
      apps={APPS.map((app) => (
        <ShellApp key={app.href} href={app.href} icon={app.icon} label={app.name}
          badge={badges[app.href] ?? null}
          current={[app.href, ...(app.also ?? [])].some((href) => within(path, href))} />
      ))}
      account={me
        ? (
          <>
            {/* A phone's head has no room for it, so there it is on the account's page. */}
            {me.member ? <ShellApp className="rail-invite" href="/invite" icon={<IconMail />} label="Invite a neighbor" current={within(path, '/invite')} /> : null}
            <ShellAccount href="/account" name={me.name || me.email || 'Signed in'} hue={me.id ? hueOf(me.id) : 'b'} current={ACCOUNT.some((href) => within(path, href))} />
          </>
        )
        : <Button size="sm" block href={signIn}>Sign in</Button>}
    >
      {children}
    </Shell>
  );
}
