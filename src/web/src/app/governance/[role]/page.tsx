import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { ROLES, isRole, readPage, roleHref } from '../../../governance';
import { readRole, whoIsHere } from '../../../server/api';
import { Page } from '../../../site/Page';
import { Role } from './Role';

export const metadata: Metadata = { title: 'Who does what · Inside Escala' };

// One role's page, for the accounts allowed to see the governance section.
// The service keeps the page itself to the same accounts, whatever this does.
export default async function RolePage({ params }: { params: Promise<{ role: string }> }) {
  const { role } = await params;
  if (!isRole(role)) notFound();
  const me = await whoIsHere();
  if (!me) redirect(`/signin?return=${encodeURIComponent(roleHref(role))}`);
  if (!me.governance) notFound();
  const kept = await readRole(role);
  if (!kept) notFound();
  const { title, html } = readPage(kept.markdown, ROLES.find((each) => each.slug === role)!.name);
  return (
    <Page me={me}>
      <Role slug={role} title={title} html={html} />
    </Page>
  );
}
