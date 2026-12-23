import * as React from 'react';

// The parts of one page, named in a row on a rule. The one being shown is in
// ink over a cobalt line; the rest are quiet. A tab may carry a count. The
// page shows the part that goes with what is picked.
export function Tabs({
  tabs = [],               // [{ value, label, count }]
  value = undefined,       // the tab shown, when the page holds it
  defaultValue = undefined, // the tab shown to begin with, when the component holds it
  onChange = null,         // (value) => void
  label = undefined,       // the row's accessible name
  className = '',
  ...rest
}) {
  const [held, setHeld] = React.useState(defaultValue ?? (tabs[0] && tabs[0].value));
  const shown = value !== undefined ? value : held;
  const row = React.useRef(null);

  function pick(next) {
    if (value === undefined) setHeld(next);
    if (onChange) onChange(next);
  }
  // The arrow keys move along the row, as a tab list should.
  function onKeyDown(event) {
    const step = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0;
    if (!step || tabs.length === 0) return;
    event.preventDefault();
    const at = Math.max(0, tabs.findIndex((tab) => tab.value === shown));
    const next = tabs[(at + step + tabs.length) % tabs.length];
    pick(next.value);
    const button = row.current && row.current.querySelectorAll('[role="tab"]')[tabs.indexOf(next)];
    if (button) button.focus();
  }

  return (
    <div className={['es-tabs', className].filter(Boolean).join(' ')} role="tablist" aria-label={label} ref={row} onKeyDown={onKeyDown} {...rest}>
      {tabs.map((tab) => (
        <button key={tab.value} type="button" role="tab" aria-selected={tab.value === shown} tabIndex={tab.value === shown ? 0 : -1}
          onClick={() => pick(tab.value)}>
          {tab.label}{tab.count != null ? <span className="es-tabs__count">{tab.count}</span> : null}
        </button>
      ))}
    </div>
  );
}
