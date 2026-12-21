import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { readOverview, whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';
import { ResultsView } from './Results';

export const metadata: Metadata = { title: 'Survey results · Inside Escala' };

// For the accounts allowed to see the results. Anyone else signed in finds
// nothing here, and someone not signed in is asked to. The service keeps the
// results themselves to the same accounts, whatever this page does.
export default async function ResultsPage() {
  const me = await whoIsHere();
  if (!me) redirect('/signin?return=%2Fresults');
  if (!me.results) notFound();
  return (
    <Page me={me}>
      <ResultsView arrived={await readOverview()} />
    </Page>
  );
}
