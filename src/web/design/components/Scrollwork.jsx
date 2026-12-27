import * as React from 'react';

// The building's scrollwork at a threshold: where a page is arrived at, where
// something begins or ends, where there is nothing yet. The upper and lower
// pieces frame a few words of our own.
export function Scrollwork({
  part = 'both',           // 'both' frames the words · 'top' · 'bottom'
  tone = 'ink',            // the scrollwork's ink: 'ink' · 'faint' · 'reverse' · 'cobalt' · 'pale'
  width = 168,             // the scrollwork's width in px; 160 or more
  title = null,            // a place's name, in marquee capitals
  line = null,             // a line in the reading face's italic
  note = null,             // a quiet line in the interface face
  className = '',
  children = null,         // anything else between the two pieces
  ...rest
}) {
  const cls = ['es-scrollwork', `es-scrollwork--${tone}`, className].filter(Boolean).join(' ');
  return (
    <div className={cls} style={{ '--es-scrollwork-width': `${width}px` }} {...rest}>
      {part !== 'bottom' ? <span className="es-scrollwork__top" aria-hidden="true" /> : null}
      {title != null ? <p className="es-scrollwork__title">{title}</p> : null}
      {line != null ? <p className="es-scrollwork__line">{line}</p> : null}
      {note != null ? <p className="es-scrollwork__note">{note}</p> : null}
      {children}
      {part !== 'top' ? <span className="es-scrollwork__bottom" aria-hidden="true" /> : null}
    </div>
  );
}
