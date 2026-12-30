// A meeting's documents. One found to have sensitive data in it is named and
// can't be opened, and the page says why and where else to ask for it.

import { type Paper, fullDay, meetingName, paperHref } from '../../archive';

export const Papers = ({ papers }: { papers: readonly Paper[] }) => (
  <ul className="arc-papers">
    {papers.map((paper) => (
      <li key={paper.id}>
        {paper.blocked
          ? <span className="arc-blocked">{paper.title} (blocked)</span>
          : <a href={paperHref(paper.id)} target="_blank" rel="noreferrer" aria-label={`${paper.title}, ${meetingName(paper.kind)}, ${fullDay(paper.date)}`}>{paper.title}</a>}
      </li>
    ))}
  </ul>
);

/** Why some of these can't be opened. Nothing, where all of them can. */
export const Blocked = ({ papers }: { papers: readonly Paper[] }) => papers.some((each) => each.blocked) ? (
  <p className="arc-note">Records marked “blocked” were found to include sensitive data, so they can’t be opened here. They may be available on BuildingLink, or by sending a records request to the General Manager.</p>
) : null;
