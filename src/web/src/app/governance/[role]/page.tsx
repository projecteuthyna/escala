import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { PAGES, isPage, readPage } from '../../../governance';
import { readRole, whoIsHere } from '../../../server/api';
import { Page } from '../../../site/Page';
import { Role } from './Role';

type Props = { params: Promise<{ role: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { role } = await params;
  return { title: `${PAGES.find((each) => each.slug === role)?.name ?? 'Governance'} · Inside Escala` };
}

// An owner's part, or one role's page, for everyone.
export default async function RolePage({ params }: Props) {
  const { role } = await params;
  if (!isPage(role)) notFound();
  const me = await whoIsHere();
  const kept = await readRole(role);
  if (!kept) notFound();
  const { title, html } = readPage(kept.markdown, PAGES.find((each) => each.slug === role)!.name);
  return (
    <Page me={me} asks>
      <Role slug={role} title={title} html={html} />
    </Page>
  );
}
