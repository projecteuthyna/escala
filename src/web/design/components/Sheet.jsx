import * as React from 'react';

// One thing to do or to look at, lifted off the page on a sheet of its own.
export function Sheet({
  as: Tag = 'section',
  title = null,            // a question, or what it is
  note = null,             // a quiet line at the foot
  className = '',
  children,
  ...rest
}) {
  const id = React.useId();
  return (
    <Tag className={['es-sheet', className].filter(Boolean).join(' ')} aria-labelledby={title != null ? id : undefined} {...rest}>
      {title != null ? <h3 className="es-sheet__title" id={id}>{title}</h3> : null}
      {children}
      {note != null ? <p className="es-sheet__note">{note}</p> : null}
    </Tag>
  );
}
