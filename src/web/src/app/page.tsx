// The home page: the suggestion box.

import { redirect } from 'next/navigation';
import { listSurveys, whoIsHere } from '../server/api';
import { Page } from '../site/Page';
import { Welcome } from './Home';

// The first survey's link was given to residents as this page's address. So
// while that survey is open, someone who hasn't taken it lands on it from here.
const GIVEN_AS_HOME = 'resident-app';

export default async function HomePage() {
  const [me, surveys] = await Promise.all([whoIsHere(), listSurveys()]);
  if (surveys.some((s) => s.slug === GIVEN_AS_HOME && s.state === 'open' && !s.taken)) redirect(`/surveys/${GIVEN_AS_HOME}`);
  return (
    <Page me={me}>
      <Welcome />
    </Page>
  );
}
