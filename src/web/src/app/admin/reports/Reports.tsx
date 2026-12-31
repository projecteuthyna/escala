'use client';

// The messages people have asked us to look at. Each is shown by itself, with
// nothing said around it, and is either left as it is or deleted for everyone.

import Link from 'next/link';
import { useState } from 'react';
import { type Reported, personHref } from '../../../admin';
import { send } from '../../../api';
import { Button } from '../../../../design/components/index.js';
import { Confirm } from '../../../site/Confirm';
import { moment } from '../../../site/results';

export function Reports({ arrived }: { arrived: Reported[] | null }) {
  const [reports, setReports] = useState(arrived ?? []);
  const [deleting, setDeleting] = useState<Reported | null>(null);
  const [failed, setFailed] = useState(false);

  async function settle(report: Reported, how: 'keep' | 'delete'): Promise<boolean> {
    setFailed(false);
    const status = await send(`/api/admin/reports/${report.message}/${how}`);
    // 404 is one that is gone already: deleted by whoever wrote it, or settled on another screen.
    if (status !== null && status !== 404) return false;
    setReports((all) => all.filter((each) => each.message !== report.message));
    return true;
  }

  return (
    <main className="adm">
      <h2 className="sv-display">{arrived === null ? 'The reports didn’t open just now.' : reports.length === 0 ? 'No reports are waiting.' : 'Reported messages'}</h2>
      {failed ? <p className="adm-wrong" role="alert">That didn’t go through. Try again in a moment.</p> : null}
      {reports.map((report) => (
        <section key={report.message} className="adm-report" aria-label={`From ${report.byName}`}>
          <p className="adm-quiet"><Link href={personHref(report.by)} prefetch={false}>{report.byName}</Link>, {report.room ? `in ${report.room}` : 'in a private message'}, {moment(report.at)}</p>
          <blockquote>{report.text}</blockquote>
          <p className="adm-quiet">Reported by {report.reportedBy.join(', ')}, {moment(report.reportedAt)}</p>
          <div className="adm-report-acts">
            <Button variant="secondary" onClick={() => void settle(report, 'keep').then((done) => setFailed(!done))}>Leave it</Button>
            <Button variant="quiet" onClick={() => setDeleting(report)}>Delete the message</Button>
          </div>
        </section>
      ))}
      <Confirm open={deleting !== null} title="Delete this message?" keep="Keep it" act="Delete it" failure="The message wasn’t deleted. Try again in a moment."
        onAct={async () => {
          if (!deleting || !(await settle(deleting, 'delete'))) return false;
          setDeleting(null);
          return true;
        }} onClose={() => setDeleting(null)}>
        <p>It’s deleted for everyone in the conversation. Whoever wrote it isn’t told.</p>
      </Confirm>
    </main>
  );
}
