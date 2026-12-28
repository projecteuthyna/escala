// What the admin pages share: who may open them, and the band with the ways around.

import { notFound, redirect } from 'next/navigation';
import type { ReactNode } from 'react';
import { ADMIN, INVITATIONS, PEOPLE, SURVEYS } from '../admin';
import { signInPath } from '../membership';
import { whoIsHere } from '../server/api';
import { Band, Pill, Pills } from '../../design/components/index.js';
import { Page } from './Page';

const PLACES = [[ADMIN, 'Overview'], [PEOPLE, 'People'], [INVITATIONS, 'Invitations'], [SURVEYS, 'Surveys']] as const;

/**
 * An admin page. Anyone else signed in finds nothing here, and someone not
 * signed in is asked to, and comes back to `path`. The service keeps what the
 * pages show to the same accounts, whatever this does. `at` is the part of
 * Admin it is in, and `bare` leaves the band out, for a page that is printed.
 */
export async function forAdmins(path: string, at: (typeof PLACES)[number][0], page: (now: Date) => Promise<ReactNode>, bare = false): Promise<ReactNode> {
  const me = await whoIsHere();
  if (!me) redirect(signInPath(path));
  if (!me.admin) notFound();
  const shown = await page(new Date());
  return (
    <Page me={me}>
      {bare ? null : (
        <Band title="Admin">
          <Pills label="Admin">
            {PLACES.map(([href, name]) => <Pill key={href} href={href} current={href === at}>{name}</Pill>)}
          </Pills>
        </Band>
      )}
      {shown}
    </Page>
  );
}
