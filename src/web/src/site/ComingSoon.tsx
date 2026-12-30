// The page of an app that isn't open yet, the same for everyone: what will be
// there, and a box for what people would like there.

import type { ReactNode } from 'react';
import { Band, Opening, Page as Front } from '../../design/components/index.js';
import { whoIsHere } from '../server/api';
import { Feedback } from './Feedback';
import { Page } from './Page';

/** `title` is the headline, `ask` what the box asks, and `children` the paragraphs under the headline. */
export async function ComingSoon({ name, title, ask, children }: { name: string; title: string; ask: string; children: ReactNode }) {
  return (
    <Page me={await whoIsHere()}>
      <Band title={name} />
      <Front className="front soon" aside={<Feedback ask={ask} />} opening={<><Opening title={title} />{children}</>} />
    </Page>
  );
}
