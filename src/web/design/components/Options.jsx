import * as React from 'react';
import { IconCheck } from './Icons.jsx';

// A list of options to pick from, on one raised sheet. Nothing is drawn
// between the options and there are no boxes to tick: a picked option takes
// the cobalt tint and a check at its end. `multiple` picks any; without it,
// one. A write-in is a second sheet under the list, and writing in it is
// picking it.
export function Options({
  options = [],            // [{ value, label, line }]
  multiple = false,
  defaultValue = undefined, // multiple: an array of values; otherwise one value
  onChange = null,         // (value) => void, with the array or the one value
  none = null,             // multiple only: { value, label }, an option that stands alone
  writeIn = null,          // multiple only: { placeholder, label, maxLength, defaultValue, onChange }
  label = undefined,       // the group's accessible name, when no heading names it
  name = undefined,
  className = '',
  ...rest
}) {
  const auto = React.useId();
  const group = name || auto;
  const [picked, setPicked] = React.useState(() => (multiple ? (defaultValue || []) : (defaultValue ?? '')));
  const [written, setWritten] = React.useState((writeIn && writeIn.defaultValue) || '');
  const isPicked = (value) => (multiple ? picked.includes(value) : picked === value);

  function pick(next) {
    setPicked(next);
    if (onChange) onChange(next);
  }
  function write(text) {
    setWritten(text);
    if (writeIn && writeIn.onChange) writeIn.onChange(text);
  }
  function toggle(value, on) {
    if (!multiple) return pick(value);
    // The option that stands alone clears the rest, and anything else clears it.
    if (none && value === none.value) {
      if (on && written) write('');
      return pick(on ? [value] : []);
    }
    const others = picked.filter((v) => v !== value && !(none && v === none.value));
    pick(on ? [...others, value] : others);
  }
  function onWrite(event) {
    const text = event.target.value;
    write(text);
    if (text.trim() && none && picked.includes(none.value)) pick([]);
  }

  const row = ({ value, label: words, line = null }, apart = false) => (
    <label key={value} className={['es-options__option', apart ? 'es-options__option--apart' : ''].filter(Boolean).join(' ')}>
      <input type={multiple ? 'checkbox' : 'radio'} name={group} value={value} checked={isPicked(value)}
        onChange={(event) => toggle(value, event.target.checked)} />
      <span>{words}{line != null ? <small>{line}</small> : null}</span>
      <IconCheck />
    </label>
  );

  return (
    <div className={['es-options', className].filter(Boolean).join(' ')} {...rest}>
      <div className="es-options__list" role={multiple ? 'group' : 'radiogroup'} aria-label={label}>
        {options.map((option) => row(option))}
        {multiple && none ? row(none, true) : null}
      </div>
      {multiple && writeIn ? (
        <label className={['es-options__writein', written.trim() ? 'es-options__writein--picked' : ''].filter(Boolean).join(' ')}>
          <input type="text" value={written} onChange={onWrite} maxLength={writeIn.maxLength ?? 200}
            placeholder={writeIn.placeholder} aria-label={writeIn.label || writeIn.placeholder} />
          <IconCheck />
        </label>
      ) : null}
    </div>
  );
}
