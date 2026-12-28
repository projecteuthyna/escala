import type { Metadata } from 'next';
import { SURVEYS, surveyHref } from '../../../../admin';
import { readSurveyResults } from '../../../../server/api';
import { forAdmins } from '../../../../site/Admin';
import { SurveyResultsView } from './SurveyResults';

interface Props { params: Promise<{ slug: string }> }

export const metadata: Metadata = { title: 'Survey results · Admin · Inside Escala' };

export default async function SurveyResultsPage({ params }: Props) {
  const { slug } = await params;
  return forAdmins(surveyHref(slug), SURVEYS, async () => <SurveyResultsView slug={slug} arrived={await readSurveyResults(slug)} />);
}
