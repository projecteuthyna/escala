import * as React from 'react';

// Something that is on or off, and takes effect as it is pressed: its name,
// a quiet line saying what is so now, and the switch at the end of the row.
// The whole row is the target. Give `checked` and the page holds the state;
// without it the switch holds its own, from `defaultChecked`.
export function Switch({
  label = null,            // what is on or off; without it, give aria-label
  line = null,             // what is so now, on or off
  checked = undefined,
  defaultChecked = undefined,
  onChange = null,         // (on) => void
  disabled = false,
  id = undefined,
  className = '',
  style = undefined,       // onto the row as a whole, as className is
  ...rest                  // onto the control
}) {
  const auto = React.useId();
  const name = id || auto;
  const held = checked !== undefined ? { checked } : { defaultChecked };
  return (
    <label className={['es-switch', className].filter(Boolean).join(' ')} style={style}>
      {label != null || line != null ? (
        <span className="es-switch__words">
          {label != null ? <span className="es-switch__label" id={`${name}-label`}>{label}</span> : null}
          {line != null ? <span className="es-switch__line" id={`${name}-line`}>{line}</span> : null}
        </span>
      ) : null}
      <input aria-labelledby={label != null ? `${name}-label` : undefined} aria-describedby={line != null ? `${name}-line` : undefined}
        {...rest} {...held} id={name} className="es-switch__control" type="checkbox" role="switch" disabled={disabled}
        onChange={(event) => { if (onChange) onChange(event.target.checked); }} />
    </label>
  );
}
