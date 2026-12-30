// A story, laid out from what is in it. A letter stands whole beside our
// headline. Anything else has what is to be read in one column and what is to
// be looked up in another, one after the other on a phone.

import Link from 'next/link';
import type { ReactNode } from 'react';
import { Scrollwork } from '../../../design/components/index.js';
import { monthOf } from '../../meetings';
import { type Contact, type Dated, type Piece, type Story, byAddress, detailOf, documentHref, outOn, partId, partsToList, sorted, sourceOf, whenOf } from '../../news';
import { IconDocument } from '../../site/Icons';
import { Schedule } from './Schedule';

type Of<K extends Piece['kind']> = Extract<Piece, { kind: K }>;

const Contacts = ({ contacts }: { contacts: Contact[] }) => (
  <ul className="story-contacts">
    {contacts.map(({ name, role, email, phone }) => (
      <li key={name}>
        <span><b>{name}</b>{role ? <small>{role}</small> : null}</span>
        <span>
          {phone ? <a href={`tel:${phone.replace(/[^\d+]/g, '')}`}>{phone}</a> : null}
          {email ? <a href={`mailto:${email}`}>{email}</a> : null}
        </span>
      </li>
    ))}
  </ul>
);

/** A paragraph as it was written, with an email address to press where there is one. */
const Said = ({ words }: { words: string }) => <p>{byAddress(words).map((each, at) => (at % 2 ? <a key={at} href={`mailto:${each}`}>{each}</a> : each))}</p>;

const Name = ({ each }: { each: Dated }) => (each.page ? <Link prefetch={false} href={each.page}>{each.title}</Link> : <>{each.title}</>);

/** Things that each have a day of their own. What is over is folded away, unless nothing else is left. */
function Days({ dates, today }: { dates: Dated[]; today: string }) {
  const { coming, over } = sorted(dates, today);
  const past = <ul className="story-past">{over.map((each, at) => <li key={at}><b><Name each={each} /></b><small>{[whenOf(each, today), detailOf(each, today)].filter(Boolean).join(', ')}</small></li>)}</ul>;
  return (
    <>
      {coming.length > 0 ? (
        <ul className="story-days">
          {coming.map((each, at) => (
            <li key={at}>
              <i><small>{monthOf(each.on)}</small>{Number(each.on.slice(8))}</i>
              <span><b><Name each={each} /></b><small>{detailOf(each, today)}</small></span>
            </li>
          ))}
        </ul>
      ) : null}
      {over.length === 0 ? null : coming.length === 0 ? past : <details><summary>Earlier</summary>{past}</details>}
    </>
  );
}

/** Things some of which run for a while, by name. What is over goes last, and quiet. */
function Runs({ dates, today }: { dates: Dated[]; today: string }) {
  const { coming, over } = sorted(dates, today);
  const item = (each: Dated, at: number, past: boolean) => (
    <li key={`${past} ${at}`} className={past ? 'story-over' : undefined}><b><Name each={each} /></b>{each.place ? <small>{each.place}</small> : null}<small>{whenOf(each, today)}</small></li>
  );
  return <ul className="story-runs">{coming.map((each, at) => item(each, at, false))}{over.map((each, at) => item(each, at, true))}</ul>;
}

function body(piece: Piece, today: string): ReactNode {
  switch (piece.kind) {
    case 'dates': return piece.dates.some((each) => each.until) ? <Runs dates={piece.dates} today={today} /> : <Days dates={piece.dates} today={today} />;
    case 'schedule': return <Schedule days={piece.days} today={today} />;
    case 'contacts': return <Contacts contacts={piece.contacts} />;
    default: return <>{piece.words.map((each, at) => <Said key={at} words={each} />)}{piece.kind === 'text' && piece.contacts ? <Contacts contacts={piece.contacts} /> : null}</>;
  }
}

const Part = ({ piece, today }: { piece: Exclude<Piece, Of<'letter'>>; today: string }) => (
  <section id={piece.title ? partId(piece.title) : undefined}>{piece.title ? <h3>{piece.title}</h3> : null}{body(piece, today)}</section>
);

const Letter = ({ letter }: { letter: Of<'letter'> }) => (
  <article className="paper" aria-label="The letter">
    <Scrollwork className="paper-head" width={156}><p>Escala</p></Scrollwork>
    {letter.words.map((each, at) => (letter.headings?.includes(each) ? <h3 key={at}>{each}</h3> : <Said key={at} words={each} />))}
    {letter.signed ? <p className="paper-signed">{letter.signed.map((each, at) => <span key={at}>{each}</span>)}</p> : null}
  </article>
);

export function StoryPage({ story, today }: { story: Story; today: string }) {
  const letter = story.pieces.find((each) => each.kind === 'letter');
  const rest = story.pieces.filter((each) => each.kind !== 'letter');
  const read = rest.filter((each) => each.kind === 'text');
  const look = rest.filter((each) => each.kind !== 'text');
  // Whom to call is at the end, where people look for it.
  const listed = partsToList([...read, ...look].flatMap((each) => (each.kind === 'contacts' ? [] : each.title ?? [])));
  const parts = (pieces: typeof rest) => pieces.map((piece, at) => <Part key={at} piece={piece} today={today} />);
  const documents = story.documents.length === 0 ? null : (
    <ul className="story-documents">
      {story.documents.map((name, at) => <li key={at}><a href={documentHref(story.slug, at)} target="_blank" rel="noreferrer"><IconDocument size={20} /><span><b>{name}</b><small>PDF</small></span></a></li>)}
    </ul>
  );
  const opening = (
    <div className="story-open">
      <p className="news-when">{[outOn(story.day, today), sourceOf(story.source)].filter(Boolean).join(' · ')}</p>
      <h2>{story.headline}</h2>
      {story.line ? <p className="story-say">{story.line}</p> : null}
      {story.draft ? <p className="story-draft">This is a draft. Only admins can see it.</p> : null}
      {listed.length > 0 ? <nav className="story-parts" aria-label="In this story">{listed.map((title) => <a key={title} href={`#${partId(title)}`}>{title}</a>)}</nav> : null}
    </div>
  );
  if (letter) {
    return (
      <main className="story">
        <div className="story-in story-in--letter">
          {opening}
          <div className="story-letter"><Letter letter={letter} />{rest.length > 0 ? <div className="story-read">{parts(rest)}</div> : null}{documents}</div>
        </div>
      </main>
    );
  }
  return (
    <main className="story">
      <div className={read.length > 0 && look.length > 0 ? 'story-in story-in--two' : 'story-in'}>
        {opening}
        {read.length > 0 ? <div className="story-read">{parts(read)}</div> : null}
        {look.length > 0 ? <div className="story-look">{parts(look)}</div> : null}
        {documents}
      </div>
    </main>
  );
}
