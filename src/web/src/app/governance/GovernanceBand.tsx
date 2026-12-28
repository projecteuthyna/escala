'use client';

// Governance's band: its name, how it works, the archive, and the row of dates. Whatever is
// open is marked on it, a date or a pill.

import { Band, Carousel, DateCard, Pill, Pills } from '../../../design/components/index.js';
import { IconBookOpen, IconSearch } from '../../../design/components/Icons.jsx';
import { ARCHIVE_HREF } from '../../archive';
import { HOW_HREF } from '../../governance';
import { type Listed, lineOf, meetingHref, monthOf, nameOf, onTheRow } from '../../meetings';

/** `open` is the open date, and nothing on How it works or in the archive, which `archive` says. */
export function GovernanceBand({ list, now, open, archive = false }: { list: Listed[]; now: Date; open?: string; archive?: boolean }) {
  const row = onTheRow(list, now, open);
  return (
    <Band
      title="Governance"
      over={row.length === 0 ? null : (
        <Carousel label="Dates" previousLabel="Earlier" nextLabel="Later">
          {row.map((each) => (
            <DateCard key={each.date} href={meetingHref(each.date)} current={each.date === open} month={monthOf(each.date)} day={Number(each.date.slice(8))}
              title={nameOf(each.kind)} line={lineOf(each, now)} />
          ))}
        </Carousel>
      )}
    >
      <Pills label="Any time">
        <Pill icon={<IconBookOpen />} href={HOW_HREF} current={open === undefined && !archive}>How it works</Pill>
        <Pill icon={<IconSearch />} href={ARCHIVE_HREF} current={archive}>Archive</Pill>
      </Pills>
    </Band>
  );
}
