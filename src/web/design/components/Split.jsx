import * as React from 'react';
import { IconButton } from './IconButton.jsx';
import { IconChevronLeft } from './Icons.jsx';

// A list beside what is chosen from it, filling the space it is given. Each
// side scrolls in itself. On a narrow screen it is one side or the other.
export function Split({
  as: Tag = 'div',
  show = 'side',           // on a narrow screen, which side is in front: 'side' · 'main'
  tone = 'ink',            // the side's ground: 'ink' charcoal, the default · 'marble'
  side,                    // the list
  sideLabel = undefined,   // the side's accessible name
  mainLabel = undefined,   // the main pane's accessible name
  className = '',
  children,                // the main pane
  ...rest
}) {
  return (
    <Tag className={['es-split', className].filter(Boolean).join(' ')} data-show={show} {...rest}>
      <section className={['es-split__side', tone === 'ink' ? 'es-ink' : 'es-split__side--marble'].join(' ')} aria-label={sideLabel}>{side}</section>
      <section className="es-split__main" aria-label={mainLabel}>{children}</section>
    </Tag>
  );
}

// A part of a side that scrolls in itself, taking the room that is left.
export const Scroll = React.forwardRef(function Scroll({ className = '', children, ...rest }, ref) {
  return <div ref={ref} className={['es-scroll', className].filter(Boolean).join(' ')} {...rest}>{children}</div>;
});

// The head of the main pane: the way back, what the pane is about, and
// anything at its end. With `onOpen` what it is about is a button.
export function Bar({
  onBack = null,
  backLabel = 'Back',
  backOn = 'narrow',       // when the way back shows: 'narrow' screens only · 'always'
  leading = null,          // an Avatar
  title = null,
  kind = 'label',          // how the title is set: 'label' · 'name' a person · 'place' a room
  line = null,             // a quiet line under the title
  onOpen = null,           // makes the title a button: its own page
  openLabel = undefined,   // that button's accessible name
  className = '',
  children = null,         // controls at the end
  ...rest
}) {
  const words = (
    <>
      {leading}
      <span className="es-bar__words">
        {onOpen
          ? <span className={`es-bar__title es-bar__title--${kind}`}>{title}</span>
          : <h1 className={`es-bar__title es-bar__title--${kind}`}>{title}</h1>}
        {line != null ? <span className="es-bar__line">{line}</span> : null}
      </span>
    </>
  );
  return (
    <header className={['es-bar', className].filter(Boolean).join(' ')} {...rest}>
      {onBack ? <IconButton className={backOn === 'narrow' ? 'es-bar__back--narrow' : ''} icon={<IconChevronLeft />} label={backLabel} onClick={onBack} /> : null}
      {onOpen
        ? <button type="button" className="es-bar__head" onClick={onOpen} aria-label={openLabel}>{words}</button>
        : <div className="es-bar__head">{words}</div>}
      {children}
    </header>
  );
}
