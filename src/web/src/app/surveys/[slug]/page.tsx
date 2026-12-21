import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { findSurvey, whoIsHere } from '../../../server/api';
import { Page } from '../../../site/Page';
import { Survey } from './Survey';

interface Props { params: Promise<{ slug: string }> }

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const asked = await findSurvey((await params).slug);
  return { title: asked?.definition.title ?? 'Inside Escala' };
}

// One survey, at its own address. Anyone may take an open one. Someone signed
// in is greeted by name, and isn't asked at the end to create an account.
export default async function SurveyPage({ params }: Props) {
  const { slug } = await params;
  const [asked, me] = await Promise.all([findSurvey(slug), whoIsHere()]);
  if (!asked) notFound();
  const name = me?.name.split(/\s+/)[0] || null;
  return (
    <Page plain>
      <Survey slug={asked.slug} state={asked.state} survey={asked.definition} signedIn={me !== null} name={name} />
    </Page>
  );
}
