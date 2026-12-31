'use client';

// How the site is doing: what is wrong and what is waiting first, then the
// people, the traffic, and what the site rests on. The traffic comes from the
// server logs, which take a moment, so the page asks for it once it is up.

import Link from 'next/link';
import { type ReactNode, useEffect, useState } from 'react';
import { CHECKS, type Health, INVITATIONS, JOBS, PARTS, PEOPLE, REPORTS, type Site, type TrafficRead, jobSays, mailboxHref, nobodyGetsIn, seattleDay } from '../../admin';
import { read } from '../../api';
import { List, Row } from '../../../design/components/index.js';
import { count, moment } from '../../site/results';
import { Opened } from './Opened';

/** How something is doing, in words with a mark beside them. */
function State({ health, children }: { health: Health; children: ReactNode }) {
  return <span className={`adm-state adm-state--${health}`}>{children}</span>;
}

function Figure({ n, label, line }: { n: number | undefined; label: string; line: string }) {
  return (
    <div className="adm-figure">
      <dt>{label}</dt>
      <dd>{n ?? '–'}</dd>
      <dd className="adm-figure-line">{line}</dd>
    </div>
  );
}

const seconds = (ms: number): string => (ms < 1000 ? `${Math.round(ms)} ms` : `${(ms / 1000).toFixed(1)} s`);

function TrafficPart({ read: got, today }: { read: TrafficRead | null; today: string }) {
  if (got === null) return <p className="adm-quiet" role="status">Reading the server logs.</p>;
  if (!got.traffic) {
    return (
      <p className="adm-quiet">
        {got.state === 'refused' ? 'The site isn’t allowed to read its server logs yet. That is a grant in Azure.' : 'The server logs didn’t answer. Reload to try again.'}
      </p>
    );
  }
  const { days, failures, signIns, typicalMs, slowMs } = got.traffic;
  return (
    <>
      <Opened days={days} today={today} />
      {typicalMs === undefined ? null : (
        <p className="adm-quiet">Half of all pages come back within {seconds(typicalMs)}{slowMs === undefined ? '' : `, and 95 in 100 within ${seconds(slowMs)}`}.</p>
      )}
      <h3 className="adm-sub">Signing in</h3>
      <p className="adm-quiet">
        {count(signIns.finished, 'sign-in', 'sign-ins')} finished in 30 days, and {signIns.unfinished} didn’t.
        {signIns.lastUnfinishedAt ? ` The last that didn’t was ${moment(signIns.lastUnfinishedAt)}. A few are ordinary: someone cancels, or finishes in a different browser.` : ''}
      </p>
      <h3 className="adm-sub">Errors</h3>
      {failures.length === 0 ? <p className="adm-quiet">The site hasn’t failed at a request in 30 days.</p> : (
        <div className="sources-wrap">
          <table className="sources">
            <thead><tr><th>Part of the site</th><th>Error</th><th>Times</th><th>Last</th></tr></thead>
            <tbody>
              {failures.map((f) => (
                <tr key={`${f.what} ${f.status}`}><td>{PARTS[f.what] ?? f.what}</td><td className="es-value">{f.status}</td><td className="es-value">{f.count}</td><td>{moment(f.lastAt)}</td></tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}

const STATES = { ok: ['good', 'Working'], refused: ['bad', 'Not allowed'], down: ['bad', 'Not answering'] } as const;

export function Overview({ site, now: at }: { site: Site | null; now: string }) {
  const [traffic, setTraffic] = useState<TrafficRead | null>(null);
  useEffect(() => {
    void read<TrafficRead>('/api/admin/traffic').then((got) => setTraffic(got ?? { state: 'down' }));
  }, []);

  if (site === null) {
    return <main className="adm"><h2 className="sv-display">The site’s service isn’t answering.</h2></main>;
  }
  const now = new Date(at);
  const jobs = site.jobs.map((job) => ({ job, ...jobSays(job, now, site.runningSince) }));
  const { pending, numbers, busyLinks = [], mailboxes = [] } = site;
  const unread = mailboxes.flatMap(({ address, unread: n = 0 }) => (n > 0 ? [{ address, n }] : []));
  const shut = mailboxes.filter((m) => m.state !== 'ok');
  const mail = shut.find((m) => m.state === 'refused') ?? shut[0];
  const wrong = [
    ...site.checks.filter((c) => c.state !== 'ok').map((c) => `${CHECKS[c.name].name}: ${STATES[c.state][1].toLowerCase()}`),
    ...shut.map((m) => `Mail to ${m.address}: ${STATES[m.state][1].toLowerCase()}`),
    ...jobs.filter((j) => j.health === 'bad').map((j) => `${JOBS[j.job.name]?.name ?? j.job.name}: ${j.says.toLowerCase()}`),
    ...(traffic?.traffic && nobodyGetsIn(traffic.traffic.signIns) ? [`Signing in: ${traffic.traffic.signIns.unfinishedLately} didn’t finish in the last day, and none did`] : []),
  ];
  const reports = pending?.reports ?? 0;
  const waiting = pending ? [
    ...(pending.asking > 0 ? [`${count(pending.asking, 'person is', 'people are')} asking to join`] : []),
    ...(pending.waiting > 0 ? [`${count(pending.waiting, 'code hasn’t', 'codes haven’t')} been entered`] : []),
    ...(pending.changes > 0 ? [`${count(pending.changes, 'name or unit has', 'names or units have')} changed`] : []),
  ] : [];

  return (
    <main className="adm">
      <header>
        <h2 className="sv-display">{wrong.length + busyLinks.length === 0 ? 'The site is working.' : 'Something needs a look.'}</h2>
        {wrong.length > 0 ? <p className="adm-wrong">{wrong.join(' · ')}</p> : null}
      </header>

      {waiting.length + busyLinks.length + unread.length + reports > 0 ? (
        <List card label="Waiting for you">
          {reports > 0 ? <Row title={count(reports, 'message was reported', 'messages were reported')} line="Someone in the conversation asked us to look" go href={REPORTS} /> : null}
          {busyLinks.map((each, at) => <Row key={`link ${at}`} wrap title={`${each.joined} people joined with ${each.by ? `${each.by}’s` : 'one neighbor’s'} invitation in a day`} line="It still works. Cancel it if it got into the wrong hands." go href={INVITATIONS} />)}
          {unread.map(({ address, n }) => <Row key={address} title={count(n, 'unread message', 'unread messages')} line={`${address}, in Outlook`} go href={mailboxHref(address)} />)}
          {waiting.map((what) => <Row key={what} title={what} go href={PEOPLE} />)}
        </List>
      ) : null}

      <section aria-labelledby="adm-people">
        <h2 className="adm-head" id="adm-people">People <Link href={PEOPLE} prefetch={false}>See everyone</Link></h2>
        <dl className="adm-figures">
          <Figure n={numbers?.accounts} label="Accounts" line={numbers?.newAccounts === undefined ? 'Entra can’t be read' : `${numbers.newAccounts} new in 30 days`} />
          <Figure n={numbers?.members} label="Members" line={numbers ? `${numbers.newMembers} new in 30 days` : ''} />
          <Figure n={numbers?.active} label="Active in 30 days" line={numbers?.active === undefined ? 'Entra can’t be read' : 'At least'} />
        </dl>
        <p className="adm-quiet">Active is anyone who signed in or wrote a message. Someone who stays signed in and only reads isn’t counted, since the site doesn’t record visits by person.</p>
      </section>

      <section aria-labelledby="adm-traffic">
        <h2 className="adm-head" id="adm-traffic">Pages opened</h2>
        <TrafficPart read={traffic} today={seattleDay(now)} />
      </section>

      <section aria-labelledby="adm-behind">
        <h2 className="adm-head" id="adm-behind">Behind the site</h2>
        <div className="adm-two">
          <List card label="Services" level={3}>
            {site.checks.map((c) => (
              <Row key={c.name} title={CHECKS[c.name].name} line={CHECKS[c.name].line}>
                <State health={STATES[c.state][0]}>{STATES[c.state][1]}</State>
              </Row>
            ))}
            {mailboxes.length > 0 ? (
              <Row title="Mail" line={(shut.length > 0 ? shut : mailboxes).map((m) => m.address).join(', ')}>
                <State health={STATES[mail?.state ?? 'ok'][0]}>{STATES[mail?.state ?? 'ok'][1]}</State>
              </Row>
            ) : null}
          </List>
          <List card label="Recurring jobs" level={3}>
            {jobs.map(({ job, health, says }) => (
              <Row key={job.name} wrap title={JOBS[job.name]?.name ?? job.name}
                line={(
                  <>
                    {JOBS[job.name]?.line}, every {job.everyMinutes === 60 ? 'hour' : `${job.everyMinutes} minutes`}.
                    {job.succeededAt ? ` Last worked ${moment(job.succeededAt)}.` : ''}
                    {job.failure ? <span className="adm-failure">{job.failure}</span> : null}
                  </>
                )}>
                <State health={health}>{says}</State>
              </Row>
            ))}
          </List>
        </div>
        <p className="adm-quiet">
          Running since {moment(site.runningSince)}, version{' '}
          {/^[0-9a-f]{40}$/.test(site.version) ? <a href={`https://github.com/projecteuthyna/escala/commit/${site.version}`}>{site.version.slice(0, 7)}</a> : site.version}.
        </p>
      </section>
    </main>
  );
}
