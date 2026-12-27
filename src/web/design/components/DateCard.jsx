import * as React from 'react';
import { DSLink } from './DSLink.jsx';

// Something with a date, on a raised card: the day as a tear-off calendar
// shows it, what it is, and one line about it. The one that is open is edged
// in cobalt.
export function DateCard({
  month,                   // 'Feb'
  day = null,              // 25; left out, the month stands alone until the day is set
  title,                   // what it is, in a few words
  line = null,             // one quiet line
  current = false,         // what the page is showing
  href = null,
  onClick = null,
  className = '',
  ...rest
}) {
  const props = {
    className: ['es-datecard', className].filter(Boolean).join(' '),
    onClick: onClick || undefined,
    ...(current ? { 'aria-current': 'page' } : {}),
    ...rest,
  };
  const words = (
    <>
      <span className={['es-datecard__date', day == null ? 'es-datecard__date--month' : ''].filter(Boolean).join(' ')}>
        {day != null ? <><small>{month}</small> {day}</> : month}
      </span>{' '}
      <span className="es-datecard__words">
        <span className="es-datecard__title">{title}</span>{' '}
        {line != null ? <span className="es-datecard__line">{line}</span> : null}
      </span>
    </>
  );
  if (href != null) return <DSLink href={href} {...props}>{words}</DSLink>;
  return <button type="button" {...props}>{words}</button>;
}
