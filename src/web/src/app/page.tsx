// The home page: the suggestion box.

import { whoIsHere } from '../server/api';
import { Page } from '../site/Page';
import { Welcome } from './Home';

export default async function HomePage() {
  const me = await whoIsHere();
  return (
    <Page me={me}>
      <Welcome />
    </Page>
  );
}
