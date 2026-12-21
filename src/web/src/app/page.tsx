// The home page: the way in to the survey, or, for someone who has taken it,
// the suggestion box.

import { surveyTaken, whoIsHere } from '../server/api';
import { Page } from '../site/Page';
import { Welcome } from './Home';

export default async function HomePage() {
  const [me, taken] = await Promise.all([whoIsHere(), surveyTaken()]);
  return (
    <Page me={me}>
      <Welcome taken={taken} />
    </Page>
  );
}
