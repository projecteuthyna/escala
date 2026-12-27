'use client';

// One of our own governance pages: the others beside it, and the page as a document.

import Link from 'next/link';
import { Contents, Document } from '../../../../design/components/index.js';
import { HOW_HREF, PAGES, type PageSlug, pageHref } from '../../../governance';

/** `html` is the page's body, made from Markdown on the server with any HTML in it escaped. */
export function Role({ slug, title, html }: { slug: PageSlug; title: string; html: string }) {
  const part = slug === 'your-part' ? null : 'Who does what';
  return (
    <main className="gov-role">
      <p className="gov-trail es-value--small"><Link href={HOW_HREF} prefetch={false}>How it works</Link> <span aria-hidden="true">/</span> {part ?? title}</p>
      <div className="gov-frame">
        <Contents className="gov-side" title="Governance" items={PAGES.map((page) => ({ href: pageHref(page.slug), label: page.name }))} current={pageHref(slug)} />
        <Document className="gov-read" kind={part} title={title} html={html} />
      </div>
    </main>
  );
}
