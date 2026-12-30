// The page of an app that isn't open yet, the same for everyone: what will be
// there, and a box for what people would like there. What it says is kept with
// the rest of the site's words, and without them it says only that it is coming.

import { Band, Opening, Page as Front } from '../../design/components/index.js';
import { readComingSoon, whoIsHere } from '../server/api';
import { Feedback } from './Feedback';
import { Page } from './Page';

export async function ComingSoon({ app, name }: { app: string; name: string }) {
  const [me, kept] = await Promise.all([whoIsHere(), readComingSoon(app)]);
  const { title, paragraphs, ask } = kept ?? { title: `${name} is coming soon.`, paragraphs: [], ask: 'What would you like to see here?' };
  return (
    <Page me={me}>
      <Band title={name} />
      <Front
        className="front soon" aside={<Feedback ask={ask} />}
        opening={<><Opening title={title} />{paragraphs.map((each) => <p key={each} className="soon-say">{each}</p>)}</>}
      />
    </Page>
  );
}
