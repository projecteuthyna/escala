'use client';

// The site's navigation: the places there are, in the masthead. A new part of
// the site is one more entry in PLACES.

import Link from 'next/link';
import { usePathname } from 'next/navigation';

const PLACES: ReadonlyArray<{ href: string; name: string }> = [
  { href: '/', name: 'Suggestion box' },
  { href: '/surveys', name: 'Surveys' },
];

/** Whether a page is a place, or under it. */
const within = (path: string, href: string): boolean => (href === '/' ? path === '/' : path === href || path.startsWith(`${href}/`));

export function Nav() {
  const path = usePathname();
  return (
    <nav className="nav" aria-label="Site">
      <ul>
        {PLACES.map((place) => (
          <li key={place.href}>
            <Link href={place.href} prefetch={false} aria-current={within(path, place.href) ? 'page' : undefined}>{place.name}</Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}
