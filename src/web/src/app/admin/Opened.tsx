'use client';

// Pages opened on each of the last thirty days, by people signed in and not.

import { useState } from 'react';
import { type DayOpened, thirtyDays, topOf } from '../../admin';
import { day } from '../../site/results';

const PARTS = [['signedIn', 'Signed in', 'in'], ['notSignedIn', 'Not signed in', 'out']] as const;

export function Opened({ days: counted, today }: { days: DayOpened[]; today: string }) {
  const [at, setAt] = useState<number | null>(null);
  const days = thirtyDays(counted, today);
  const totalOf = (d: DayOpened): number => d.signedIn + d.notSignedIn;
  const top = topOf(Math.max(...days.map(totalOf)));
  const share = (n: number): string => `${(n / top) * 100}%`;
  const sum = (part: 'signedIn' | 'notSignedIn'): number => days.reduce((all, d) => all + d[part], 0);
  const first = counted[0]?.day;
  const shown = at === null ? null : days[at];

  return (
    <figure className="adm-chart">
      <figcaption>
        {PARTS.map(([part, name, key]) => (
          <span key={part}><i className={`adm-key adm-key--${key}`} />{name} <b>{sum(part)}</b></span>
        ))}
        <span className="adm-reading" aria-hidden="true">{shown ? `${day(shown.day)}: ${shown.signedIn} signed in, ${shown.notSignedIn} not` : ''}</span>
      </figcaption>
      <div className="adm-plot" onPointerLeave={() => setAt(null)} aria-hidden="true">
        <span className="adm-line" style={{ bottom: '100%' }}><b>{top}</b></span>
        <span className="adm-line" style={{ bottom: '50%' }}><b>{top / 2}</b></span>
        {days.map((d, i) => (
          <div key={d.day} className={i === at ? 'adm-day is-at' : 'adm-day'} onPointerEnter={() => setAt(i)}>
            {d.notSignedIn > 0 ? <i className="adm-bar adm-bar--out" style={{ height: share(d.notSignedIn) }} /> : null}
            {d.signedIn > 0 ? <i className="adm-bar adm-bar--in" style={{ height: share(d.signedIn) }} /> : null}
          </div>
        ))}
      </div>
      <div className="adm-ends" aria-hidden="true"><span>{day(days[0]!.day)}</span><span>Today</span></div>
      <details className="adm-table">
        <summary>By day</summary>
        <table className="sources">
          <thead><tr><th>Day</th><th>Signed in</th><th>Not signed in</th></tr></thead>
          <tbody>
            {days.filter((d) => totalOf(d) > 0).reverse().map((d) => (
              <tr key={d.day}><td>{day(d.day)}</td><td className="es-value">{d.signedIn}</td><td className="es-value">{d.notSignedIn}</td></tr>
            ))}
          </tbody>
        </table>
      </details>
      <p className="adm-quiet">
        Counted from the server logs, which are kept for 30 days{first && first > days[0]!.day ? ` and begin ${day(first)}` : ''}. Scanners aren’t counted. Neither are the sign-up pages or a survey while it is being taken.
      </p>
    </figure>
  );
}
