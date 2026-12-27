import * as React from 'react';
import { DSLink } from './DSLink.jsx';

// What can be opened in an app at any time: a row of small round-ended
// buttons on the Band. The one that is open is outlined there, as a date card is.
export function Pills({
  label = undefined,       // the row's accessible name
  className = '',
  children,                // Pill
  ...rest
}) {
  return <nav className={['es-pills', className].filter(Boolean).join(' ')} aria-label={label} {...rest}>{children}</nav>;
}

export function Pill({
  icon = null,             // a glyph
  current = false,         // what the page is showing
  href = null,
  onClick = null,
  className = '',
  children,                // two or three words
  ...rest
}) {
  const props = {
    className: ['es-pill', className].filter(Boolean).join(' '),
    onClick: onClick || undefined,
    ...(current ? { 'aria-current': 'page' } : {}),
    ...rest,
  };
  if (href != null) return <DSLink href={href} {...props}>{icon}<span>{children}</span></DSLink>;
  return <button type="button" {...props}>{icon}<span>{children}</span></button>;
}
