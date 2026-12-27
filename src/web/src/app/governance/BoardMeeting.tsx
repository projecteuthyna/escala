// A Board meeting. Everyone sees that there is one and when. A member sees
// where it is, how to join, and what is on the agenda, or what was decided;
// anyone else finds the door there.

import type { ReactNode } from 'react';
import { Button, Opening, Page as Front, Sheet } from '../../../design/components/index.js';
import { IconCalendar } from '../../../design/components/Icons.jsx';
import type { Me } from '../../api';
import { type Item, type Listed, type Meeting, calendarHref, dayOf, hourOf, meetingHref, nextOf, stageOf, weekdayOf } from '../../meetings';
import type { Mine } from '../../membership';
import { listMeetings, readMeeting, readMembership } from '../../server/api';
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
  if (meeting.minutes) return ['The minutes are in.', 'What was decided, and how the vote went.'];
  if (past) return meeting.agenda ? ['Minutes to come.', 'The agenda is here now.'] : ['Minutes to come.', 'What was decided will be here.'];
  if (meeting.agenda) return ['The agenda is out.', meeting.zoom ? 'Read it, and join on Zoom.' : 'Read it before the meeting.'];
  return meeting.zoom ? ['Join on Zoom.', 'Or in person. The agenda isn’t out yet.'] : ['Come to the meeting.', 'See where it is. The agenda isn’t out yet.'];
}

export async function BoardMeeting({ meeting, list, me, now }: { meeting: Listed; list: Listed[]; me: Me | null; now: Date }) {
  const { date } = meeting;
  const seen: Meeting | null = me?.member ? await readMeeting(date) : null;
  // Someone who has an account and never entered an invitation code enters it here.
  const mine: Mine | null = me && !seen ? await readMembership() : null;
  const stage = stageOf(meeting, now);
  const past = stage === 'over';
  const next = nextOf(list, now);
  const zoom = seen?.zoom;

  // One button is filled: the calendar until the day, then Zoom. Someone who has the door has the button on it.
  const calendar = (filled: boolean) => <Button key="calendar" size="lg" shape="pill" variant={filled ? 'primary' : 'secondary'} href={calendarHref(date)} leftIcon={<IconCalendar />}>Add to calendar</Button>;
  const join = (filled: boolean) => zoom ? <Button key="join" size="lg" shape="pill" variant={filled ? 'primary' : 'secondary'} href={zoom.link} target="_blank" rel="noreferrer">Join on Zoom</Button> : null;
  const upcoming = next && next.date > date ? <Button size="lg" shape="pill" variant={seen ? 'primary' : 'secondary'} href={meetingHref(next.date)}>Go to {dayOf(next.date)}</Button> : null;

  const opening = past ? (
    <Opening title={`The Board met ${dayOf(date)}.`} actions={upcoming}>{meeting.minutes ? 'The minutes are in.' : 'Minutes to come.'}</Opening>
  ) : (
    <Opening
      when={stage === 'today' ? hourOf(meeting.time) : `${weekdayOf(date)}, ${hourOf(meeting.time)}`}
      title={`The Board meets ${stage === 'today' ? 'today' : dayOf(date)}.`}
      actions={!seen ? calendar(false) : stage === 'today' && zoom ? <>{join(true)}{calendar(false)}</> : <>{calendar(true)}{join(false)}</>}
    >
      Owners can speak at the start and near the end.
    </Opening>
  );

  const [title, line] = waiting(meeting, past);
  let aside: ReactNode = null;
  if (!seen) {
    // Someone signed in whom the service can't place just now finds no door, since signing in again wouldn't help.
    if (!me || (mine && mine.state !== 'member')) aside = <Door mine={mine} path={meetingHref(date)} title={title}>{line}</Door>;
  } else if (!past) {
    aside = (
      <Sheet title="Where">
        <dl className="meet-where">
          <dt>In person</dt><dd>{seen.place}, {hourOf(meeting.time)}</dd>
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
    <Page me={me}>
      <GovernanceBand list={list} now={now} open={date} />
      <Front className="front" opening={opening} aside={aside}>
        {seen ? (
          <>
            {seen.decided ? <Part title="What was decided"><Items items={seen.decided} past /></Part> : null}
            {seen.raised ? <Part title="What owners raised"><p className="meet-say">{seen.raised}</p></Part> : null}
            {seen.parts.map((part) => <Part key={part.title} title={part.title}><p className="meet-say">{part.text}</p></Part>)}
            {seen.decided || (past && seen.usual) ? null : (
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
