'use client';

// Who is on each day: one day's names, and a small calendar to pick another.

import { useState } from 'react';
import { dayOf, weekdayOf } from '../../meetings';
import { type OnDuty, daysOn, namesOf, openOn } from '../../news';

const WEEK = ['S', 'M', 'T', 'W', 'T', 'F', 'S'];

export function Schedule({ days, today }: { days: OnDuty[]; today: string }) {
  const [picked, setPicked] = useState(() => openOn(days, today));
  const all = [...days].sort((a, b) => a.on.localeCompare(b.on));
  const [first, last] = [all[0], all.at(-1)];
  if (!first || !last) return null;
  const on = all.find((each) => each.on === picked) ?? first;
  // Whole days from the Sunday before the first, so each stands under its weekday.
  const cells: string[] = [];
  for (let day = daysOn(first.on, -new Date(`${first.on}T12:00:00Z`).getUTCDay()); day <= last.on; day = daysOn(day, 1)) cells.push(day);
  const named = (day: string): string => `${weekdayOf(day)}, ${dayOf(day)}`;
  return (
    <>
      <div role="status">
        <p className="duty-day">{on.on === today ? 'Today, ' : ''}{named(on.on)}</p>
        <p className="duty-names">{namesOf(on.names)}</p>
      </div>
      <div className="duty" role="group" aria-label="Pick a day">
        {WEEK.map((day, at) => <span key={at} aria-hidden="true">{day}</span>)}
        {cells.map((day) => all.some((each) => each.on === day)
          ? <button key={day} type="button" className={day === today ? 'duty-today' : undefined} aria-pressed={day === on.on} aria-label={named(day)} onClick={() => setPicked(day)}>{Number(day.slice(8))}</button>
          : <i key={day} />)}
      </div>
    </>
  );
}
