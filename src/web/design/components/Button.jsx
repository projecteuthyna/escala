import { DSLink } from './DSLink.jsx';

// One button shape, four fills. An icon-only button is the same button made
// square: pass `icon` and a `label` and no children. On a touch screen every
// size is control-lg tall.
export function Button({
  variant = 'primary',
  size = 'md',
  shape = 'square',        // 'square' the usual corners · 'pill' round ends
  pressed = undefined,     // a button that stays pressed: true or false
  block = false,
  leftIcon = null,
  rightIcon = null,
  icon = null,             // icon-only: the glyph, with `label` as its name
  label = null,            // icon-only: the accessible name and tooltip
  href = null,
  type = 'button',
  disabled = false,
  className = '',
  children,
  ...rest
}) {
  const iconOnly = icon != null && children == null;
  const cls = [
    'es-btn',
    `es-btn--${variant}`,
    `es-btn--${size}`,
    shape === 'pill' ? 'es-btn--pill' : '',
    block ? 'es-btn--block' : '',
    iconOnly ? 'es-btn--icon' : '',
    className,
  ].filter(Boolean).join(' ');

  const content = iconOnly ? (
    <span className="es-ico" aria-hidden="true">{icon}</span>
  ) : (
    <>
      {leftIcon ? <span className="es-ico" aria-hidden="true">{leftIcon}</span> : null}
      {children != null ? <span>{children}</span> : null}
      {rightIcon ? <span className="es-ico" aria-hidden="true">{rightIcon}</span> : null}
    </>
  );
  const name = iconOnly && label ? { 'aria-label': label, title: label } : {};

  if (href && !disabled) {
    return (
      <DSLink className={cls} href={href} {...name} {...rest}>{content}</DSLink>
    );
  }
  return (
    <button className={cls} type={type} disabled={disabled} aria-pressed={pressed} {...name} {...rest}>{content}</button>
  );
}
