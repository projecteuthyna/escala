import type { Metadata } from 'next';
import Link from 'next/link';
import { Brief, Briefs } from '../../../../design/components/index.js';
import { IconArrowRight } from '../../../../design/components/Icons.jsx';
import { RULES_HREF, type RoleSlug, documentHref, pageHref } from '../../../governance';
import { whoIsHere } from '../../../server/api';
import { Page } from '../../../site/Page';
import { theMeetings } from '../BoardMeeting';
import { GovernanceBand } from '../GovernanceBand';

export const metadata: Metadata = { title: 'How it works · Inside Escala' };

/** An owner's part, in brief: when each thing comes up, and what it is. They are all on the one page. */
const PART: ReadonlyArray<{ when: string; name: string; about: string }> = [
  {
    when: 'Any time', name: 'Keep up',
    about: 'Owners can go to Board meetings, read the minutes, and see the budget, the accounts and the contracts.',
  },
  {
    when: 'At every meeting', name: 'Have your say',
    about: 'Part of every Board meeting is set aside for owners to speak. You can also join a committee or run for the Board.',
  },
  {
    when: 'When there is a vote', name: 'Decide',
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

/** The laws: when each applies, what it is, and where the Legislature keeps it. */
const LAWS: ReadonlyArray<{ when: string; name: string; about: string; href?: string }> = [
  {
    when: 'Before all three documents', name: 'What the law gives you',
    about: 'Board meetings that are open to you, records you can see, and a budget that comes to the owners before it takes effect. Nothing in the documents can take these away.',
  },
  {
    when: 'Until 2028', name: 'Washington Condominium Act', href: 'https://app.leg.wa.gov/RCW/default.aspx?cite=64.34',
    about: 'The law Escala was set up under. It covers how the Association is run and the records it keeps.',
  },
  {
    when: 'Partly now, fully from 2028', name: 'Common Interest Ownership Act', href: 'https://app.leg.wa.gov/RCW/default.aspx?cite=64.90',
    about: 'The newer law. Its rules on meetings and budgets already apply to Escala, and the rest follows in 2028.',
  },
];

// For everyone, signed in or not.
export default async function HowItWorksPage() {
  const [me, { list, now }] = await Promise.all([whoIsHere(), theMeetings()]);
  return (
    <Page me={me}>
      <GovernanceBand list={list} now={now} />
      <main className="gov">
        <div className="gov-top">
          <h2>Escala belongs to its owners.</h2>
          <p>The owners elect a Board to run the building on their behalf, and the Board hires a company to do the daily work. Here is how that works, and where you come in.</p>
        </div>
        <Briefs
          id="your-part" title="Your part in it"
          note={<>As much or as little as you like.<Link prefetch={false} className="es-brief__go gov-go" href={pageHref('your-part')}>Your part in it <IconArrowRight size={16} /></Link></>}
        >
          {PART.map((each) => <Brief key={each.name} label={each.when} title={each.name}>{each.about}</Brief>)}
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
        <Briefs id="laws" title="The laws" note="State law comes before anything the Association writes.">
          {LAWS.map((each) => (
            <Brief key={each.name} label={each.when} title={each.name} href={each.href} link={each.href ? 'Read the act' : undefined}>{each.about}</Brief>
          ))}
        </Briefs>
      </main>
    </Page>
  );
}
