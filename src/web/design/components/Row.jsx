import * as React from 'react';
import { DSLink } from './DSLink.jsx';
import { IconChevronRight } from './Icons.jsx';

// A list of rows, with an optional label over it. `card` groups the rows on
// one sheet with hairlines between them, for settings and the people in a room.
export function List({
  label = null,            // the small capitals over the list
  level = 2,               // the label's heading level
  card = false,
  className = '',
  children,
  ...rest
}) {
  const Heading = `h${level}`;
  const rows = React.Children.toArray(children);
  return (
    <div className={['es-list', card ? 'es-list--card' : '', className].filter(Boolean).join(' ')} {...rest}>
      {label != null ? <Heading className="es-list__label">{label}</Heading> : null}
      <ul>{rows.map((row, at) => <li key={row.key ?? at}>{row}</li>)}</ul>
    </div>
  );
}

// One row: something at its start, a name or a title with a line under it,
// and at its end a time, a count, a note or controls. With `onClick` or
// `href` the whole row is the control.
export function Row({
  leading = null,          // an Avatar, or a glyph
  name = null,             // a person's or a place's name, in the reading face
  title = null,            // any other first line, in the interface face
  line = null,             // the quiet second line
  meta = null,             // a time or a date, at the top of the end
  badge = null,            // a Badge, under the meta
  note = null,             // a quiet word at the end: "Owner"
  go = false,              // a chevron at the end: the row leads somewhere
  strong = false,          // something here is new
  current = false,         // the row whose thing is open beside the list
  wrap = false,            // let the second line run on, where the row holds controls
  tone = undefined,        // 'critical' for a row that takes something away
  href = null,
  onClick = null,
  className = '',
  children = null,         // controls at the end, on a row that is not itself one
  ...rest
}) {
  const cls = ['es-row', strong ? 'es-row--strong' : '', wrap ? 'es-row--wrap' : '', tone ? `es-row--${tone}` : '', className].filter(Boolean).join(' ');
  const inner = (
    <>
      {leading}
      <span className="es-row__main">
        {name != null ? <span className="es-row__name">{name}</span> : null}
        {title != null ? <span className="es-row__title">{title}</span> : null}
        {line != null ? <span className="es-row__line">{line}</span> : null}
      </span>
      {meta != null || badge != null ? <span className="es-row__meta"><span>{meta}</span>{badge}</span> : null}
      {note != null ? <span className="es-row__note">{note}</span> : null}
      {children != null ? <span className="es-row__end">{children}</span> : null}
      {go ? <IconChevronRight className="es-row__go" size={16} /> : null}
    </>
  );
  const state = current ? { 'aria-current': 'true' } : {};
  if (href) return <DSLink className={cls} href={href} {...state} {...rest}>{inner}</DSLink>;
  if (onClick) return <button type="button" className={cls} onClick={onClick} {...state} {...rest}>{inner}</button>;
  return <div className={cls} {...state} {...rest}>{inner}</div>;
}
