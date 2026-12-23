import * as React from 'react';

// A count, or a dot when there is nothing to count. Lime says new; the
// figures on it are ink.
export function Badge({
  tone = 'new',            // 'new' lime · 'accent' cobalt · 'quiet' stone
  label = undefined,       // what the count means, for a screen reader: "4 new"
  className = '',
  children = null,         // the figures; without them, a dot
  ...rest
}) {
  const cls = ['es-badge', `es-badge--${tone}`, children == null ? 'es-badge--dot' : '', className].filter(Boolean).join(' ');
  return <span className={cls} aria-label={label} role={label ? 'img' : undefined} {...rest}>{children}</span>;
}
