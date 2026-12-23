import * as React from 'react';

// A line to type on, where a form is the right thing: a label over a raised
// field, and a quiet hint under it. For something a person keeps and comes
// back to change, such as their name. `code` is the field for a code read off
// a letter or an email: centered capitals, spaced wide.
export function Field({
  label = null,            // the words over the field; without them, give aria-label
  hint = null,             // the quiet line under it
  code = false,
  id = undefined,
  className = '',
  style = undefined,       // onto the field as a whole, as className is
  ...rest                  // onto the input: value, onChange, type, maxLength, autoComplete
}) {
  const auto = React.useId();
  const name = id || auto;
  const codeProps = code ? { autoComplete: 'one-time-code', autoCapitalize: 'characters', spellCheck: false } : {};
  return (
    <div className={['es-field', code ? 'es-field--code' : '', className].filter(Boolean).join(' ')} style={style}>
      {label != null ? <label htmlFor={name}>{label}</label> : null}
      <input type="text" {...codeProps} {...rest} id={name} aria-describedby={hint != null ? `${name}-hint` : undefined} />
      {hint != null ? <p className="es-field__hint" id={`${name}-hint`}>{hint}</p> : null}
    </div>
  );
}
