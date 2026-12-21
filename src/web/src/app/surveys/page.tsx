import type { Metadata } from 'next';
import { listSurveys, whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';
import { SurveyList } from './Surveys';

export const metadata: Metadata = { title: 'Surveys · Inside Escala' };

export default async function SurveysPage() {
  const [me, surveys] = await Promise.all([whoIsHere(), listSurveys()]);
  return (
    <Page me={me}>
      <SurveyList surveys={surveys} results={me?.results ?? false} />
    </Page>
  );
}
