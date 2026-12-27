// A page about the site itself: the others beside it, and the page as a document.

import type { Metadata } from 'next';
import { Contents, Document } from '../../design/components/index.js';
import { readPage } from '../governance';
import { OURS, type OurSlug, ourHref } from '../ours';
import { whoIsHere } from '../server/api';
import { readText } from '../server/text';
import { Page } from './Page';

const entry = (slug: OurSlug) => OURS.find((each) => each.slug === slug)!;

export const titled = (slug: OurSlug): Metadata => ({ title: `${entry(slug).name} · Inside Escala` });

export async function Ours({ slug }: { slug: OurSlug }) {
  const [me, source] = await Promise.all([whoIsHere(), readText(slug)]);
  const { name, meta } = entry(slug);
  const { title, html } = readPage(source, name);
  return (
    <Page me={me}>
      <main className="gov-role">
        <div className="gov-frame">
          <Contents className="gov-side" title="Inside Escala" items={OURS.map((each) => ({ href: ourHref(each.slug), label: each.name }))} current={ourHref(slug)} />
          <Document className="gov-read ours" title={title} meta={meta} html={html} />
        </div>
      </main>
    </Page>
  );
}
