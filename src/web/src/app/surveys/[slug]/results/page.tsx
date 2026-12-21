import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { readSurveyResults, whoIsHere } from '../../../../server/api';
import { Page } from '../../../../site/Page';
import { SurveyResultsView } from './SurveyResults';

interface Props { params: Promise<{ slug: string }> }

export const metadata: Metadata = { title: 'Survey results · Inside Escala' };

// For the accounts allowed to see results. Anyone else signed in finds
// nothing here, and someone not signed in is asked to, and comes back here.
// The service keeps the results themselves to the same accounts.
export default async function SurveyResultsPage({ params }: Props) {
  const { slug } = await params;
  const me = await whoIsHere();
  if (!me) redirect(`/signin?return=${encodeURIComponent(`/surveys/${slug}/results`)}`);
  if (!me.results) notFound();
  const results = await readSurveyResults(slug);
  return (
    <Page me={me}>
      <SurveyResultsView slug={slug} arrived={results} />
    </Page>
  );
}
