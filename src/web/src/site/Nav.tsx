'use client';

// The site's navigation: the places there are, in the masthead. A new part of
// the site is one more entry in PLACES. A place that is `for` something is
// shown only to the accounts that may see it.

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import type { Me } from '../api';

const PLACES: ReadonlyArray<{ href: string; name: string; for?: 'governance' | 'messages' | 'directory' | 'membership' }> = [
  { href: '/', name: 'Suggestion box' },
  { href: '/surveys', name: 'Surveys' },
  { href: '/messages', name: 'Messages', for: 'messages' },
  { href: '/directory', name: 'Directory', for: 'directory' },
  { href: '/governance', name: 'Governance', for: 'governance' },
  { href: '/membership', name: 'Membership', for: 'membership' },
];

/** Whether a page is a place, or under it. */
const within = (path: string, href: string): boolean => (href === '/' ? path === '/' : path === href || path.startsWith(`${href}/`));

export function Nav({ me }: { me: Me | null }) {
  const path = usePathname();
  return (
    <nav className="nav" aria-label="Site">
      <ul>
        {PLACES.filter((place) => !place.for || me?.[place.for] === true).map((place) => (
          <li key={place.href}>
            <Link href={place.href} prefetch={false} aria-current={within(path, place.href) ? 'page' : undefined}>{place.name}</Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}
