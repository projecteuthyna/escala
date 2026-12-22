import { notFound, redirect } from 'next/navigation';
import { DOCUMENTS, type DocumentSlug, documentHref, readOfficial } from '../../governance';
import { readGoverningDocument, whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';
import { Official } from './Official';

// The Declaration or the Bylaws, for the accounts allowed to see the
// governance section. The service keeps the document itself to the same
// accounts, whatever this does.
export async function GoverningDocument({ slug }: { slug: DocumentSlug }) {
  const me = await whoIsHere();
  if (!me) redirect(`/signin?return=${encodeURIComponent(documentHref(slug))}`);
  if (!me.governance) notFound();
  const kept = await readGoverningDocument(slug);
  if (!kept) notFound();
  return (
    <Page me={me}>
      <Official at={documentHref(slug)} read={readOfficial(kept.html, DOCUMENTS.find((each) => each.slug === slug)!.name)} />
    </Page>
  );
}
