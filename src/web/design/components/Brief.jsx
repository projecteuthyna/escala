import * as React from 'react';
import { DSLink } from './DSLink.jsx';
import { IconArrowRight } from './Icons.jsx';

// A brief: one thing in a few lines, with the way to its page. An optional
// small label, the name, a short blurb of two or three sentences, and a link
// under it. Lies flat: nothing is drawn around a brief.
export function Brief({
  label = null,            // the small line over the name: who, when, or how it changes
  title,                   // the name
  href = null,             // the thing's page
  link = null,             // the link's words under the blurb
  className = '',
  children,                // the blurb
  ...rest
}) {
  return (
    <div className={['es-brief', className].filter(Boolean).join(' ')} {...rest}>
      {label != null ? <p className="es-brief__label">{label}</p> : null}
      <h3 className="es-brief__title">{title}</h3>
      {children != null ? <p className="es-brief__about">{children}</p> : null}
      {href != null && link != null ? (
        <DSLink className="es-brief__go" href={href}>{link} <IconArrowRight size={16} /></DSLink>
      ) : null}
    </div>
  );
}

// Briefs side by side: as many columns as fit, three on a wide page. With a
// `title` it is a section of a hub: a rule above, the title and an optional
// note in a column on the left, the briefs to its right.
export function Briefs({
  title = null,            // the section's heading, in a column to the left
  note = null,             // a line under the heading on how the briefs relate
  id,
  className = '',
  children,                // the Brief elements
  ...rest
}) {
  const grid = <div className="es-briefs__grid">{children}</div>;
  if (title == null) {
    return <div id={id} className={['es-briefs', className].filter(Boolean).join(' ')} {...rest}>{grid}</div>;
  }
  const headId = id ? `${id}-title` : undefined;
  return (
    <section id={id} aria-labelledby={headId} className={['es-briefs', 'es-briefs--section', className].filter(Boolean).join(' ')} {...rest}>
      <div className="es-briefs__head">
        <h2 className="es-briefs__title" id={headId}>{title}</h2>
        {note != null ? <p className="es-briefs__note">{note}</p> : null}
      </div>
      {grid}
    </section>
  );
}
