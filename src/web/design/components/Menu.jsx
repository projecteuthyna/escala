import * as React from 'react';

// A short menu that opens from a button: the few things a list can start.
// It closes when something is chosen, on Escape, and on a press outside it.
export function Menu({
  button,                  // the control that opens it: an IconButton or a Button
  label = undefined,       // the menu's accessible name, when the button's is not enough
  align = 'end',           // which edge of the button the sheet lines up with: 'start' · 'end'
  className = '',
  children,                // MenuItems
  ...rest
}) {
  const [open, setOpen] = React.useState(false);
  const root = React.useRef(null);
  React.useEffect(() => {
    if (!open) return undefined;
    const outside = (event) => { if (root.current && !root.current.contains(event.target)) setOpen(false); };
    const escape = (event) => { if (event.key === 'Escape') setOpen(false); };
    document.addEventListener('pointerdown', outside);
    document.addEventListener('keydown', escape);
    return () => {
      document.removeEventListener('pointerdown', outside);
      document.removeEventListener('keydown', escape);
    };
  }, [open]);
  const opener = React.cloneElement(button, {
    'aria-haspopup': 'menu',
    'aria-expanded': open,
    onClick: (event) => {
      if (button.props.onClick) button.props.onClick(event);
      setOpen(!open);
    },
  });
  return (
    <div className={['es-menu', className].filter(Boolean).join(' ')} ref={root} {...rest}>
      {opener}
      {open ? <div className={`es-menu__sheet es-menu__sheet--${align} es-marble`} role="menu" aria-label={label} onClick={() => setOpen(false)}>{children}</div> : null}
    </div>
  );
}

export function MenuItem({
  icon = null,             // a glyph, on a round tint
  title,
  line = null,             // a quiet line under the title
  onSelect = null,
  className = '',
  ...rest
}) {
  return (
    <button type="button" role="menuitem" className={['es-menu__item', className].filter(Boolean).join(' ')} onClick={onSelect} {...rest}>
      {icon ? <span className="es-menu__icon" aria-hidden="true">{icon}</span> : null}
      <span className="es-menu__words"><span className="es-menu__title">{title}</span>{line != null ? <span className="es-menu__line">{line}</span> : null}</span>
    </button>
  );
}
