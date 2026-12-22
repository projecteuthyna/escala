'use client';

// One role's page: the three roles beside it, and the page as a document.

import Link from 'next/link';
import { Contents, Document } from '../../../../design/components/index.js';
import { ROLES, type RoleSlug, roleHref } from '../../../governance';

/** `html` is the page's body, made from Markdown on the server with any HTML in it escaped. */
export function Role({ slug, title, html }: { slug: RoleSlug; title: string; html: string }) {
  return (
    <main className="gov-role">
      <p className="gov-trail es-value--small"><Link href="/governance" prefetch={false}>Governance</Link> <span aria-hidden="true">/</span> Who does what</p>
      <div className="gov-frame">
        <Contents className="gov-side" title="Who does what" items={ROLES.map((role) => ({ href: roleHref(role.slug), label: role.name }))} current={roleHref(slug)} />
        <Document className="gov-read" kind="Who does what" title={title} html={html} />
      </div>
    </main>
  );
}
