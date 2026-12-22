import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { Brief, Briefs } from '../../../design/components/index.js';
import { RULES_HREF, type RoleSlug, documentHref, roleHref } from '../../governance';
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

/** The governing documents: how each is changed, what it is, and the words on the way to it. */
const DOCUMENTS: ReadonlyArray<{ href: string; how: string; name: string; about: string; link: string }> = [
  {
    href: documentHref('declaration'), how: 'Changed by 67% of the owners’ votes', name: 'The Declaration', link: 'Read the Declaration',
    about: 'What you own and what you owe, often called the CC&Rs. It draws the line between your unit and the shared parts of the building, and fixes your share of the costs and of the votes. It comes with the unit and binds every owner.',
  },
  {
    href: documentHref('bylaws'), how: 'Changed by a majority vote of the owners', name: 'The Bylaws', link: 'Read the Bylaws',
    about: 'How the owners and the Board make decisions: meetings, elections, how votes are counted, and what the Board may do.',
  },
  {
    href: RULES_HREF, how: 'Changed by a vote of the Board', name: 'The rules', link: 'See the rules',
    about: 'Daily life in the building: pets, parking, noise, moving in, remodeling. The Board can change them without a vote of the owners, and breaking one can bring a fine.',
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
        <Briefs id="who" title="Who does what" note="Each answers to the one before it.">
          {WHO.map((role) => (
            <Brief key={role.slug} label={role.who} title={role.name} href={roleHref(role.slug)} link={role.name}>{role.about}</Brief>
          ))}
        </Briefs>
        <Briefs id="documents" title="The governing documents" note="Each has to fit within the one before it, and all of them within the law.">
          {DOCUMENTS.map((each) => (
            <Brief key={each.href} label={each.how} title={each.name} href={each.href} link={each.link}>{each.about}</Brief>
          ))}
        </Briefs>
        <section className="gov-part" aria-labelledby="laws">
          <div className="gov-part-head">
            <h2 id="laws">The laws</h2>
            <p>The same for every condominium in Washington.</p>
          </div>
          <div className="gov-law">
          <p>
            Washington has statutes for condominiums, and they come before all three documents: nothing in the documents can take away what the law gives an owner. Among other things they set how meetings are held, how a budget is approved and which records an owner may see. Until 2028 Escala is under the <a href="https://app.leg.wa.gov/RCW/default.aspx?cite=64.34">Washington Condominium Act</a>, with parts of the newer <a href="https://app.leg.wa.gov/RCW/default.aspx?cite=64.90">Common Interest Ownership Act</a>. From 2028 the newer act applies in full. Both links go to the Legislature’s own site.
          </p>
          </div>
        </section>
      </main>
    </Page>
  );
}
