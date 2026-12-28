import type { Metadata } from 'next';
import Form from 'next/form';
import Link from 'next/link';
import type { ReactNode } from 'react';
import { Button, Opening, Page as Front, Pill, Pills, Search, Sheet } from '../../../../design/components/index.js';
import { ARCHIVE_HREF, type Found, LONGEST, type Paper, fullDay, meetingName, meetingsIn, paperHref, shortDay, yearHref, yearsOf } from '../../../archive';
import { RULES_HREF, documentHref } from '../../../governance';
import { listPapers, readMembership, searchArchive, whoIsHere } from '../../../server/api';
import { Door } from '../../../site/Door';
import { Page } from '../../../site/Page';
import { GovernanceBand } from '../GovernanceBand';
import { theMeetings } from '../OneDate';

type Props = { searchParams: Promise<{ q?: string | string[]; year?: string | string[] }> };

export const metadata: Metadata = { title: 'The archive · Inside Escala' };

const Find = ({ asked = '' }: { asked?: string }) => (
  <Form className="arc-find" action={ARCHIVE_HREF} role="search">
    <Search key={asked} name="q" label="Search the archive" placeholder="Ask a question, or name a project" defaultValue={asked} maxLength={LONGEST} required />
    <Button type="submit" size="lg" shape="pill">Search</Button>
  </Form>
);

const Governing = () => (
  <Sheet title="The governing documents">
    <ul className="arc-governing">
      <li><Link prefetch={false} href={documentHref('declaration')}>The Declaration</Link><span>What owners own and share</span></li>
      <li><Link prefetch={false} href={documentHref('bylaws')}>The Bylaws</Link><span>How the Board is chosen, and what it may do</span></li>
      <li><Link prefetch={false} href={RULES_HREF}>The rules</Link><span>Daily life in the building</span></li>
    </ul>
  </Sheet>
);

const Meetings = ({ papers, year }: { papers: Paper[]; year: string }) => (
  <section>
    <h3 className="arc-title">Meetings</h3>
    <Pills className="arc-years" label="Year">{yearsOf(papers).map((each) => <Pill key={each} href={yearHref(each)} current={each === year}>{each}</Pill>)}</Pills>
    <ul className="arc-meetings">
      {meetingsIn(papers, year).map((held) => (
        <li key={`${held.date} ${held.kind}`}>
          <span className="arc-day">{shortDay(held.date)}</span>
          <div>
            <h4>{meetingName(held.kind)}</h4>
            <ul className="arc-papers">
              {held.papers.map((paper) => (
                <li key={paper.id}><a href={paperHref(paper.id)} target="_blank" rel="noreferrer" aria-label={`${paper.title}, ${meetingName(held.kind)}, ${fullDay(held.date)}`}>{paper.title}</a></li>
              ))}
            </ul>
          </div>
        </li>
      ))}
    </ul>
  </section>
);

/** One passage: the document and where in it, then what it says. */
function Passage({ found }: { found: Found }) {
  const where = found.date ? [meetingName(found.kind), found.page ? `page ${found.page}` : null].filter(Boolean).join(' · ') : found.heading;
  return (
    <li>
      <h4>
        {found.date
          ? <a href={paperHref(found.document, found.page)} target="_blank" rel="noreferrer">{found.title}, {fullDay(found.date)}</a>
          : <Link prefetch={false} href={found.href ?? ARCHIVE_HREF}>{found.title}</Link>}
      </h4>
      {where ? <p className="arc-where">{where}</p> : null}
      <p className="arc-says">{found.body}</p>
    </li>
  );
}

async function Results({ asked }: { asked: string }) {
  const answer = await searchArchive(asked);
  if (!answer) return <p className="arc-note" role="status">The search didn’t work just now. Try again in a minute.</p>;
  if (answer.found.length === 0) return <p className="arc-note" role="status">Nothing in the records matches that. Try other words.</p>;
  return (
    <>
      <p className="arc-note" role="status">{answer.words ? 'We could only look for your exact words just now.' : 'Closest matches first.'}</p>
      <ol className="arc-found">{answer.found.map((found, at) => <Passage key={at} found={found} />)}</ol>
    </>
  );
}

// The records of the meetings and the governing documents, for members to
// search and open. Anyone else finds what is here, and the door.
export default async function ArchivePage({ searchParams }: Props) {
  const [me, { list, now }, { q, year }] = await Promise.all([whoIsHere(), theMeetings(), searchParams]);
  const papers = me?.member ? await listPapers() : null;
  const mine = me && !papers ? await readMembership() : null;
  const asked = typeof q === 'string' ? q.trim().slice(0, LONGEST) : '';

  let front: ReactNode;
  if (!papers) {
    const door = !me || (mine && mine.state !== 'member') ? <Door mine={mine} path={ARCHIVE_HREF} title="The archive is for neighbors.">Search the records since 2011, and open any of them.</Door> : null;
    front = <Front className="front" aside={door} opening={<Opening title="Look back through the records.">Agendas, minutes and meeting materials since 2011, and the documents Escala is governed by.</Opening>}>
      {door ? null : <p className="arc-note" role="status">The archive didn’t open just now. Try again in a minute.</p>}
    </Front>;
  } else if (asked) {
    front = <Front className="front" opening={<><p className="arc-back"><Link prefetch={false} href={ARCHIVE_HREF}>The archive</Link></p><Opening title="What the records say." /><Find asked={asked} /></>}><Results asked={asked} /></Front>;
  } else {
    const years = yearsOf(papers);
    const open = typeof year === 'string' && years.includes(year) ? year : years[0];
    front = (
      <Front className="front" aside={<Governing />} opening={<><Opening title="Look back through the records.">Agendas, minutes and meeting materials since 2011, and the documents Escala is governed by.</Opening><Find /></>}>
        {open ? <Meetings papers={papers} year={open} /> : null}
      </Front>
    );
  }
  return <Page me={me}><GovernanceBand list={list} now={now} archive />{front}</Page>;
}
