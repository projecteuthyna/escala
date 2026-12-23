import * as React from 'react';

const initialsOf = (name) => {
  const words = String(name || '').trim().split(/\s+/).filter(Boolean);
  return ((words[0] || '?')[0] + (words.length > 1 ? words[words.length - 1][0] : '')).toUpperCase();
};
const capitalOf = (name) => (String(name || '').trim()[0] || '?').toUpperCase();

// Who or what a row is about, where there is no picture. A person is round,
// in one of four inks, with their initials. A room or any other place is a
// stone tile with one marquee capital.
export function Avatar({
  name = '',
  mark = undefined,        // the letters shown; a person's initials or a place's first letter when not given
  hue = 'a',               // a person's ink: a, b, c or d
  shape = 'round',         // 'round' for a person · 'tile' for a room or a place
  size = 'md',             // 'xs' 22px · 'sm' 28px · 'md' 40px · 'lg' 76px
  className = '',
  ...rest
}) {
  const tile = shape === 'tile';
  const letters = mark || (tile ? capitalOf(name) : initialsOf(name));
  const cls = ['es-avatar', `es-avatar--${size}`, tile ? 'es-avatar--tile' : `es-avatar--${hue}`,
    tile && letters.length > 1 ? 'es-avatar--long' : '', className].filter(Boolean).join(' ');
  return <span className={cls} aria-hidden="true" {...rest}>{letters}</span>;
}
