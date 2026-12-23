import * as React from 'react';

// A round control that is only a glyph: the way back, the one thing a list
// starts, a close. It always has a name.
export function IconButton({
  icon,
  label,                   // the accessible name and tooltip
  tone = 'quiet',          // 'quiet' no fill · 'accent' the primary
  size = 'md',             // 'sm' 32px · 'md' 40px · 'lg' 44px
  type = 'button',
  className = '',
  ...rest
}) {
  const cls = ['es-iconbtn', `es-iconbtn--${tone}`, `es-iconbtn--${size}`, className].filter(Boolean).join(' ');
  return <button type={type} className={cls} aria-label={label} title={label} {...rest}>{icon}</button>;
}
