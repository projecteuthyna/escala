import * as React from 'react';
import { Scrollwork } from './Scrollwork.jsx';

// The cobalt across the top of an app: the app's name, the scrollwork, and
// the Pills for what can be opened at any time. What is given to `over` sits
// across its bottom edge, half on the cobalt and half on the page below: the
// Carousel of dates, or an avatar.
export function Band({
  title = null,            // the app's name; with none the scrollwork stands alone in the middle
  over = null,             // what sits across the bottom edge
  className = '',
  children = null,         // Pills
  ...rest
}) {
  const cls = ['es-band', title == null ? 'es-band--bare' : '', over != null ? 'es-band--over' : '', className].filter(Boolean).join(' ');
  return (
    <header className={cls} {...rest}>
      <div className="es-band__ground es-cobalt">
        <div className="es-band__in">
          <Scrollwork className="es-band__scrollwork" part="top" tone="pale" width={304} />
          {title != null ? <h1 className="es-band__title">{title}</h1> : null}
          {children}
        </div>
      </div>
      {over != null ? <div className="es-band__over">{over}</div> : null}
    </header>
  );
}
