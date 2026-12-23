import * as React from 'react';

// A neighbor as a list shows them: a round mark with their initials, their
// name, and whatever they chose to show: a line about themselves, their unit,
// and ways to reach them under a hairline.
const initialsOf = (name) => {
  const words = String(name || '').trim().split(/\s+/).filter(Boolean);
  return ((words[0] || '?')[0] + (words.length > 1 ? words[words.length - 1][0] : '')).toUpperCase();
};

export function Person({
  name,
  mark = undefined,        // the letters in the round mark; the name's initials when not given
  hue = 'a',               // which of the four inks the mark takes: a, b, c or d
  line = null,             // a line about them, under the name
  unit = null,             // their unit, at the end of the row
  contact = [],            // ways to reach them, each on a line of its own
  children = null,         // something at the end of the row, such as a link
  className = '',
  ...rest
}) {
  const ways = (contact || []).filter((way) => way != null && way !== '');
  return (
    <div className={['es-person', className].filter(Boolean).join(' ')} {...rest}>
      <div className="es-person__row">
        <span className={`es-person__mark es-person__mark--${hue}`} aria-hidden="true">{mark || initialsOf(name)}</span>
        <div className="es-person__words">
          <p className="es-person__name">{name}</p>
          {line ? <p className="es-person__line">{line}</p> : null}
        </div>
        {unit ? <span className="es-person__unit">{unit}</span> : null}
        {children}
      </div>
      {ways.length > 0 ? <div className="es-person__contact">{ways.map((way, at) => <p key={at}>{way}</p>)}</div> : null}
    </div>
  );
}
