'use client';

// An Association document: the governing documents beside it, and the
// document itself as a sheet under the Association's mark.

import Link from 'next/link';
import { Contents, Document } from '../../../design/components/index.js';
import { GOVERNING, HOW_HREF, type Official as Read, RULES_HREF } from '../../governance';

/**
 * `at` is the governing document being read: its own address, or the rules'
 * for one rule. `html` was made on the server from the document as it is
 * kept, with anything outside the documents' form shown as text.
 */
export function Official({ at, rule = false, read }: { at: string; rule?: boolean; read: Read }) {
  return (
    <main className="gov-role">
      <p className="gov-trail es-value--small">
        <Link href={HOW_HREF} prefetch={false}>How it works</Link> <span aria-hidden="true">/</span>{' '}
        {rule ? <Link href={RULES_HREF} prefetch={false}>The rules</Link> : 'The governing documents'}
      </p>
      <div className="gov-frame">
        <div className="gov-side">
          <Contents title="The governing documents" items={GOVERNING} current={at} />
          {read.parts.length > 0 ? (
            <Contents className="gov-parts" title="In this document" items={read.parts.map((part) => ({ href: `#${part.id}`, label: part.label }))} />
          ) : null}
        </div>
        <Document className="gov-read gov-text" official="/assets/brand/mark-cobalt.png" title={read.title} meta={read.meta} html={read.html} />
      </div>
    </main>
  );
}
