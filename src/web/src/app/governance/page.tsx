import type { Metadata } from 'next';
import { Brief, Briefs } from '../../../design/components/index.js';
import { RULES_HREF, type RoleSlug, documentHref, pageHref } from '../../governance';
import { whoIsHere } from '../../server/api';
import { Page } from '../../site/Page';

export const metadata: Metadata = { title: 'Governance · Inside Escala' };

/** An owner's part: when each thing comes up, what it is, and the words on the way to it. */
const PART: ReadonlyArray<{ part: string; when: string; name: string; about: string; link: string }> = [
  {
    part: 'keep-up', when: 'Any time', name: 'Keep up', link: 'How to keep up',
    about: 'Owners can go to Board meetings, read the minutes, and see the budget, the accounts and the contracts.',
  },
  {
    part: 'have-your-say', when: 'At every meeting', name: 'Have your say', link: 'Ways to be heard',
    about: 'Part of every Board meeting is set aside for owners to speak. You can also join a committee or run for the Board.',
  },
  {
    part: 'decide', when: 'When there is a vote', name: 'Decide', link: 'What owners decide',
    about: 'The owners choose the directors, can turn down a budget, and have the final say on the Declaration and the Bylaws.',
  },
];

/** Who does what: each role's name, what it is in a few words, and what the reader finds behind it. */
const WHO: ReadonlyArray<{ slug: RoleSlug; who: string; name: string; about: string }> = [
  {
    slug: 'association', who: 'Every owner', name: 'The Association',
    about: 'You and every other owner. Together you elect the Board, and it acts for all of you.',
  },
  {
    slug: 'board', who: 'Elected by the owners', name: 'The Board',
    about: 'Five owners, chosen by the others and unpaid. They make most of the decisions about the building, on the owners’ behalf and at meetings open to every owner.',
  },
  {
    slug: 'management-company', who: 'Hired by the Board', name: 'The management company',
    about: 'Columbia Hospitality does the daily work, from the General Manager to the concierge. It carries out the Board’s decisions, and the owners’ assessments pay for it.',
  },
];

/** The governing documents: how each is changed, what it is, and the words on the way to it. */
const DOCUMENTS: ReadonlyArray<{ href: string; how: string; name: string; about: string; link: string }> = [
  {
    href: documentHref('declaration'), how: 'Changed by 67% of the owners’ votes', name: 'The Declaration', link: 'Read the Declaration',
    about: 'What you own and what comes with owning it, often called the CC&Rs. It draws the line between your unit and the parts of the building everyone shares, and it fixes your share of the votes and of the costs.',
  },
  {
    href: documentHref('bylaws'), how: 'Changed by a majority vote of the owners', name: 'The Bylaws', link: 'Read the Bylaws',
    about: 'How the owners choose the Board and what the Board may do: elections, meetings, and how votes are counted.',
  },
  {
    href: RULES_HREF, how: 'Changed by a vote of the Board', name: 'The rules', link: 'See the rules',
    about: 'Daily life in the building: pets, parking, noise, moving in, remodeling. The Board adopts them for the owners, and every owner is sent a new rule before it takes effect. Breaking one can bring a fine.',
  },
];

// For everyone, signed in or not.
export default async function GovernancePage() {
  const me = await whoIsHere();
  return (
    <Page me={me}>
      <main className="gov">
        <div className="gov-top">
          <p className="es-eyebrow">Governance</p>
          <h1>Escala belongs to its owners.</h1>
          <p>The owners elect a Board to run the building on their behalf, and the Board hires a company to do the daily work. Here is how that works, and where you come in.</p>
        </div>
        <Briefs id="your-part" title="Your part in it" note="As much or as little as you like.">
          {PART.map((each) => (
            <Brief key={each.part} label={each.when} title={each.name} href={pageHref('your-part', each.part)} link={each.link}>{each.about}</Brief>
          ))}
        </Briefs>
        <Briefs id="who" title="Who does what" note="Each answers to the one before it.">
          {WHO.map((role) => (
            <Brief key={role.slug} label={role.who} title={role.name} href={pageHref(role.slug)} link={role.name}>{role.about}</Brief>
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
            State law comes before all three documents, and nothing in them can take away what it gives an owner. It is why Board meetings are open to you, why you can see the Association’s records, and why each budget comes to the owners before it takes effect. Until 2028 Escala is under the <a href="https://app.leg.wa.gov/RCW/default.aspx?cite=64.34">Washington Condominium Act</a>, with parts of the newer <a href="https://app.leg.wa.gov/RCW/default.aspx?cite=64.90">Common Interest Ownership Act</a>. From 2028 the newer act applies in full. Both links go to the Legislature’s own site.
          </p>
          </div>
        </section>
      </main>
    </Page>
  );
}
