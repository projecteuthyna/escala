import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound } from 'next/navigation';
import { Brief, Briefs } from '../../../../design/components/index.js';
import { IconArrowRight } from '../../../../design/components/Icons.jsx';
import { readHowItWorks } from '../../../governance';
import { readOverviewOfGovernance, whoIsHere } from '../../../server/api';
import { Page } from '../../../site/Page';
import { theMeetings } from '../OneDate';
import { GovernanceBand } from '../GovernanceBand';

export const metadata: Metadata = { title: 'How it works · Inside Escala' };

// The section's overview, for everyone, signed in or not. Its words are kept
// with the section's other documents.
export default async function HowItWorksPage() {
  const [me, { list, now }, kept] = await Promise.all([whoIsHere(), theMeetings(), readOverviewOfGovernance()]);
  const overview = readHowItWorks(kept);
  if (!overview) notFound();
  return (
    <Page me={me} asks>
      <GovernanceBand list={list} now={now} />
      <main className="gov">
        <div className="gov-top">
          <h2>{overview.title}</h2>
          <p>{overview.lead}</p>
        </div>
        {overview.sections.map((section) => (
          <Briefs
            key={section.id} id={section.id} title={section.title}
            note={section.href
              ? <>{section.note}<Link prefetch={false} className="es-brief__go gov-go" href={section.href}>{section.link} <IconArrowRight size={16} /></Link></>
              : section.note}
          >
            {section.briefs.map((each) => (
              <Brief key={each.title} label={each.label} title={each.title} href={each.href} link={each.link}>{each.about}</Brief>
            ))}
          </Briefs>
        ))}
      </main>
    </Page>
  );
}
