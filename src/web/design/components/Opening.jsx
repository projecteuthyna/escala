import * as React from 'react';

// How a page begins: when it is, what happens in one plain sentence, a line or
// two about it, and what the reader can do now.
export function Opening({
  as: Heading = 'h2',      // the headline's level
  when = null,             // 'Saturday, March 6'
  title,                   // a short sentence with a verb
  actions = null,          // one filled Button, and a quieter one at most
  more = null,             // a link to how it works
  className = '',
  children = null,         // a sentence or two
  ...rest
}) {
  return (
    <div className={['es-opening', className].filter(Boolean).join(' ')} {...rest}>
      {when != null ? <p className="es-opening__when">{when}</p> : null}
      <Heading className="es-opening__title">{title}</Heading>
      {children != null ? <p className="es-opening__say">{children}</p> : null}
      {actions != null ? <div className="es-opening__actions">{actions}</div> : null}
      {more != null ? <p className="es-opening__more">{more}</p> : null}
    </div>
  );
}
