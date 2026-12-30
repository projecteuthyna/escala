// A Board meeting, the annual meeting, or the day nominations for the Board
// close. Everyone sees what it is and when. A member sees where it is, how to
// join, and what is on the agenda, or what was decided, or how to nominate;
// anyone else finds the door there.

import type { ReactNode } from 'react';
import { Button, Opening, Page as Front, Sheet } from '../../../design/components/index.js';
import { IconCalendar } from '../../../design/components/Icons.jsx';
import type { Me } from '../../api';
import { type Paper, paperHref, papersOf } from '../../archive';
import { type Item, type Listed, type Meeting, type Stage, calendarHref, dayOf, formHref, hourOf, meetingHref, nextOf, packageHref, stageOf, weekdayOf } from '../../meetings';
import type { Mine } from '../../membership';
import { listMeetings, listPapers, readMeeting, readMembership } from '../../server/api';
import { Door } from '../../site/Door';
import { Page } from '../../site/Page';
import { GovernanceBand } from './GovernanceBand';
import { ZoomDetails } from './ZoomDetails';

const Items = ({ items, past }: { items: Item[]; past: boolean }) => (
  <ul className="meet-list">
    {items.map((item) => {
      const end = item.outcome ?? (item.speak && !past ? 'You can speak' : null);
      return <li key={item.title}><span><strong>{item.title}</strong>{item.note}</span>{end ? <span className="meet-end">{end}</span> : null}</li>;
    })}
  </ul>
);

const Part = ({ title, children }: { title: string; children: ReactNode }) => <section className="meet-part"><h3>{title}</h3>{children}</section>;

/** What the door says is behind it. */
function waiting(meeting: Listed, past: boolean): [title: string, line: string] {
  if (meeting.kind === 'nominations') return ['Run for the Board.', 'Get the form, and see where it goes.'];
  if (meeting.minutes) return ['The minutes are in.', 'What was decided, and how the vote went.'];
  if (past) return meeting.agenda ? ['Minutes to come.', 'The agenda is here now.'] : ['Minutes to come.', 'What was decided will be here.'];
  if (meeting.agenda) return ['The agenda is out.', meeting.zoom ? 'Read it, and join on Zoom.' : 'Read it before the meeting.'];
  if (meeting.kind === 'annual' && !meeting.zoom) return ['Come to the meeting.', 'See what to know before you go.'];
  return meeting.zoom ? ['Join on Zoom.', 'Or in person. The agenda isn’t out yet.'] : ['Come to the meeting.', 'See where it is. The agenda isn’t out yet.'];
}

/** The headline, and a line under it. */
function headline({ kind, date, line, minutes }: Listed, stage: Stage): [title: string, under: string | null] {
  const day = stage === 'today' ? 'today' : dayOf(date);
  if (kind === 'nominations') return stage === 'over' ? [`Nominations closed ${day}.`, null] : [`Nominations close ${day}.`, line ?? null];
  if (stage === 'over') return [kind === 'annual' ? `The annual meeting was ${day}.` : `The Board met ${day}.`, minutes ? 'The minutes are in.' : 'Minutes to come.'];
  return kind === 'annual' ? [`The annual meeting is ${day}.`, line ?? null] : [`The Board meets ${day}.`, line ?? 'Owners can speak at the start and near the end.'];
}

export async function OneDate({ meeting, list, me, now }: { meeting: Listed; list: Listed[]; me: Me | null; now: Date }) {
  const { date, kind } = meeting;
  const seen: Meeting | null = me?.member ? await readMeeting(date) : null;
  // What the archive has from it: the minutes, the agenda and what was handed out.
  const papers: Paper[] = seen ? papersOf((await listPapers()) ?? [], date, kind) : [];
  // Someone who has an account and never entered an invitation code enters it here.
  const mine: Mine | null = me && !seen ? await readMembership() : null;
  const stage = stageOf(meeting, now);
  const past = stage === 'over';
  const next = nextOf(list, now);
  const zoom = seen?.zoom;
  const hour = meeting.time ? hourOf(meeting.time) : null;
  const [name, under] = headline(meeting, stage);

  // One button is filled: the calendar until the day, then Zoom, and the form while nominations are open. Someone who has the door has the button on it.
  const calendar = (filled: boolean) => <Button key="calendar" size="lg" shape="pill" variant={filled ? 'primary' : 'secondary'} href={calendarHref(date)} leftIcon={<IconCalendar />}>Add to calendar</Button>;
  const join = (filled: boolean) => zoom ? <Button key="join" size="lg" shape="pill" variant={filled ? 'primary' : 'secondary'} href={zoom.link} target="_blank" rel="noreferrer">Join on Zoom</Button> : null;
  const form = <Button key="form" size="lg" shape="pill" href={formHref(date)} target="_blank" rel="noreferrer">Open the form</Button>;
  const upcoming = next && next.date > date ? <Button size="lg" shape="pill" variant={seen ? 'primary' : 'secondary'} href={meetingHref(next.date)}>Go to {dayOf(next.date)}</Button> : null;

  const opening = past ? (
    <Opening title={name} actions={upcoming}>{under}</Opening>
  ) : (
    <Opening
      when={[stage === 'today' ? null : weekdayOf(date), hour].filter(Boolean).join(', ') || undefined}
      title={name}
      actions={seen?.form ? <>{form}{calendar(false)}</> : !seen ? calendar(false) : stage === 'today' && zoom ? <>{join(true)}{calendar(false)}</> : <>{calendar(true)}{join(false)}</>}
    >
      {under}
    </Opening>
  );

  const [title, line] = waiting(meeting, past);
  let aside: ReactNode = null;
  if (kind === 'nominations' && past) {
    // Nothing is left to do here.
  } else if (!seen) {
    // Someone signed in whom the service can't place just now finds no door, since signing in again wouldn't help.
    if (!me || (mine && mine.state !== 'member')) aside = <Door mine={mine} path={meetingHref(date)} title={title}>{line}</Door>;
  } else if (kind === 'nominations') {
    aside = (
      <Sheet title="Where the form goes">
        <dl className="meet-where">
          {seen.email ? <><dt>By email</dt><dd><a href={`mailto:${seen.email}`}>{seen.email}</a></dd></> : null}
          {seen.place ? <><dt>In person</dt><dd>{seen.place}</dd></> : null}
        </dl>
      </Sheet>
    );
  } else if (!past) {
    aside = (
      <Sheet title="Where">
        <dl className="meet-where">
          <dt>In person</dt><dd>{seen.place ? [seen.place, hour].filter(Boolean).join(', ') : hour ? 'The place isn’t out yet.' : 'The time and place aren’t out yet.'}</dd>
          <dt>On Zoom</dt>
          {zoom ? (
            <dd>
              {zoom.number ? <span>Meeting ID {zoom.number}</span> : null}
              {zoom.passcode ? <span>Passcode {zoom.passcode}</span> : null}
              {zoom.number || zoom.passcode ? null : <a href={zoom.link} target="_blank" rel="noreferrer">Join on Zoom</a>}
            </dd>
          ) : <dd>The link isn’t out yet.</dd>}
          {zoom?.phone ? <><dt>By phone</dt><dd>{zoom.phone}{zoom.number ? ', then the meeting ID' : ''}</dd></> : null}
          {seen.earlier ? <><dt>Earlier that day</dt><dd>{seen.earlier}</dd></> : null}
        </dl>
        {seen.mayChange ? <ZoomDetails date={date} zoom={zoom ?? null} /> : null}
      </Sheet>
    );
  }

  return (
    <Page me={me} asks>
      <GovernanceBand list={list} now={now} open={date} />
      <Front className="front" opening={opening} aside={aside}>
        {seen ? (
          <>
            {seen.decided ? <Part title="What was decided"><Items items={seen.decided} past /></Part> : null}
            {seen.raised ? <Part title="What owners raised"><p className="meet-say">{seen.raised}</p></Part> : null}
            {(past && kind !== 'board' ? [] : seen.parts).map((part) => (
              <Part key={part.title} title={part.title}>
                {part.text ? <p className="meet-say">{part.text}</p> : null}
                {part.items ? <Items items={part.items} past={past} /> : null}
              </Part>
            ))}
            {papers.length > 0 ? <Part title="Documents"><ul className="arc-papers">{papers.map((each) => <li key={each.id}><a href={paperHref(each.id)} target="_blank" rel="noreferrer">{each.title}</a></li>)}</ul></Part> : null}
            {seen.package && !papers.some((each) => /package/i.test(each.title)) ? <p className="meet-package"><Button shape="pill" variant="secondary" href={packageHref(date)} target="_blank" rel="noreferrer">Open the Board package</Button></p> : null}
            {seen.decided || seen.agenda.length === 0 || (past && seen.usual) ? null : (
              <Part title={past ? 'What was on the agenda' : 'On the agenda'}>
                {seen.usual ? <p className="meet-note">The usual agenda. This meeting’s isn’t out yet.</p> : null}
                <Items items={seen.agenda} past={past} />
              </Part>
            )}
          </>
        ) : null}
      </Front>
    </Page>
  );
}

/** What the pages need to show a meeting. */
export async function theMeetings(): Promise<{ list: Listed[]; now: Date }> {
  return { list: await listMeetings(), now: new Date() };
}
