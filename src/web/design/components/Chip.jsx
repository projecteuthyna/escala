import * as React from 'react';
import { IconX } from './Icons.jsx';

// Something chosen, shown small: a neighbor picked for an invitation. With
// `onRemove` it carries a close.
export function Chip({
  leading = null,          // an Avatar at size xs, or a glyph
  onRemove = null,
  removeLabel = 'Remove',  // the close's accessible name: "Remove Ada Example"
  className = '',
  children,
  ...rest
}) {
  return (
    <span className={['es-chip', className].filter(Boolean).join(' ')} {...rest}>
      {leading}
      <span className="es-chip__words">{children}</span>
      {onRemove ? <button type="button" aria-label={removeLabel} onClick={onRemove}><IconX size={14} /></button> : null}
    </span>
  );
}
