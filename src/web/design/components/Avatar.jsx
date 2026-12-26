import * as React from 'react';
import { IconUsers } from './Icons.jsx';

const initialsOf = (name) => {
  const words = String(name || '').trim().split(/\s+/).filter(Boolean);
  return ((words[0] || '?')[0] + (words.length > 1 ? words[words.length - 1][0] : '')).toUpperCase();
};

// Who or what a row is about, where there is no picture, in one of four
// inks. A person is round, with their initials. A room or any other place
// is a tile with the people glyph.
export function Avatar({
  name = '',
  mark = undefined,        // a person's letters, when not the initials of the name
  hue = 'a',               // the ink: a, b, c or d
  shape = 'round',         // 'round' for a person · 'tile' for a room or a place
  size = 'md',             // 'xs' 22px · 'sm' 28px · 'md' 40px · 'lg' 76px
  className = '',
  ...rest
}) {
  const tile = shape === 'tile';
  const cls = ['es-avatar', `es-avatar--${size}`, `es-avatar--${hue}`, tile ? 'es-avatar--tile' : '', className].filter(Boolean).join(' ');
  return <span className={cls} aria-hidden="true" {...rest}>{tile ? <IconUsers /> : mark || initialsOf(name)}</span>;
}
