import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound, redirect } from 'next/navigation';
import { type RoleSlug, roleHref } from '../../governance';
import { whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';

export const metadata: Metadata = { title: 'Governance · Inside Escala' };

/** Who does what: each role's name, what it is in a few words, and what the reader finds behind it. */
const WHO: ReadonlyArray<{ slug: RoleSlug; who: string; name: string; about: string }> = [
  {
    slug: 'association', who: 'Every owner', name: 'The Association',
    about: 'If you own a unit at Escala, you are a member. The members elect the Board, can reject its budget, and decide any change to the Declaration or Bylaws.',
  },
  {
    slug: 'board', who: 'Five directors, elected', name: 'The Board',
    about: 'Five owners, elected by the others and unpaid. The Board makes almost every decision about the building, and its meetings are open to owners.',
  },
  {
    slug: 'management-company', who: 'Hired by the Board', name: 'The management company',
    about: 'Columbia Hospitality runs the building day to day, from the General Manager to the concierge. It carries out the Board’s decisions and does not make the rules.',
  },
];

// For the accounts allowed to see the governance section while it is being
// written. Anyone else signed in finds nothing here, and someone not signed
// in is asked to.
export default async function GovernancePage() {
  const me = await whoIsHere();
  if (!me) redirect('/signin?return=%2Fgovernance');
  if (!me.governance) notFound();
  return (
    <Page me={me}>
      <main className="gov">
        <div className="gov-top">
          <p className="es-eyebrow">Governance</p>
          <h1>How Escala is governed.</h1>
          <p>The owners govern Escala through their association. They elect a Board, and the Board hires a company to run the building.</p>
        </div>
        <section className="gov-part" aria-labelledby="who">
          <div className="gov-part-head">
            <h2 id="who">Who does what</h2>
          </div>
          <div className="gov-who">
            {WHO.map((role) => (
              <div key={role.slug}>
                <p className="es-value--small">{role.who}</p>
                <h3>{role.name}</h3>
                <p className="gov-about">{role.about}</p>
                <Link className="gov-go" href={roleHref(role.slug)} prefetch={false}>
                  {role.name}
                  <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M5 12h14" /><path d="m12 5 7 7-7 7" /></svg>
                </Link>
              </div>
            ))}
          </div>
        </section>
      </main>
    </Page>
  );
}
