import type { Metadata } from 'next';
import { whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';
import { Survey } from './Survey';

export const metadata: Metadata = { title: 'An app for Escala residents?' };

export default async function SurveyPage() {
  // Someone already signed in isn't asked, at the end, to create an account.
  const me = await whoIsHere();
  return (
    <Page plain>
      <Survey signedIn={me !== null} />
    </Page>
  );
}
