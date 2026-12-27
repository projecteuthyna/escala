import * as React from 'react';

// The light page under a Band, about whatever was picked on it. It opens with
// what the reader can do, has one thing beside that, and then the rest. On a
// phone they come in that order.
export function Page({
  as: Tag = 'main',
  opening = null,          // an Opening
  aside = null,            // one Sheet
  className = '',
  children = null,         // the rest of the page
  ...rest
}) {
  return (
    <Tag className={['es-page', aside != null ? 'es-page--aside' : '', className].filter(Boolean).join(' ')} {...rest}>
      <div className="es-page__in">
        {opening != null ? <div className="es-page__opening">{opening}</div> : null}
        {aside != null ? <div className="es-page__aside">{aside}</div> : null}
        {children != null ? <div className="es-page__rest">{children}</div> : null}
      </div>
    </Tag>
  );
}
