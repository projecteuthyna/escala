import * as React from 'react';
import { Ornament } from './Ornament.jsx';

// A conversation as it is read: turns of bubbles, with marks between them for
// a new day, for what is new, and for something that happened.
export function Thread({ className = '', children, ...rest }) {
  return <div className={['es-thread', className].filter(Boolean).join(' ')} {...rest}>{children}</div>;
}

// What one person said in a run. The reader's own turns sit at the right in
// deep cobalt; everyone else's sit at the left on a white sheet.
export function Turn({
  mine = false,
  from = null,             // who said it, over the bubbles; for a group, and never for the reader's own
  avatar = null,           // an Avatar at size sm, beside the last bubble
  at = null,               // the time, under the last bubble
  className = '',
  children,                // Bubbles
  ...rest
}) {
  return (
    <div className={['es-turn', mine ? 'es-turn--mine' : '', className].filter(Boolean).join(' ')} {...rest}>
      {avatar && !mine ? <span className="es-turn__avatar">{avatar}</span> : null}
      <div className="es-turn__col">
        {from != null && !mine ? <p className="es-turn__from">{from}</p> : null}
        {children}
        {at != null ? <p className="es-turn__at">{at}</p> : null}
      </div>
    </div>
  );
}

export function Bubble({ className = '', children, ...rest }) {
  return <p className={['es-bubble', className].filter(Boolean).join(' ')} {...rest}>{children}</p>;
}

// A mark between turns. A day and what is new are a palmette rule with a
// label under it; a note is one quiet line, for something that happened.
export function Marker({
  kind = 'day',            // 'day' · 'new' · 'note'
  className = '',
  children,
  ...rest
}) {
  const cls = ['es-marker', `es-marker--${kind}`, className].filter(Boolean).join(' ');
  if (kind === 'note') return <p className={cls} {...rest}>{children}</p>;
  return (
    <div className={cls} {...rest}>
      <Ornament size="md" tone={kind === 'new' ? 'accent' : 'quiet'} />
      <p>{children}</p>
    </div>
  );
}
