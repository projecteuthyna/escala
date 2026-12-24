import * as React from 'react';
import { DSLink } from './DSLink.jsx';
import { Avatar } from './Avatar.jsx';
import { Scrollwork } from './Scrollwork.jsx';

// The frame around the site's apps. With room it is a charcoal rail down the
// left edge: the word mark, the apps, and at the foot the reader's account or
// the way to sign in, closed by the scrollwork. Without room it is a charcoal
// head with the word mark and the account, and a bar of the apps along the
// bottom. The app that is open has everything else.
export function Shell({
  mark = null,             // the word mark's small cut in its reverse ink: an <img>
  homeHref = '/',          // where the word mark leads
  apps = null,             // the ShellApps
  appsLabel = 'Apps',      // the accessible name of the list of apps
  account = null,          // a ShellAccount, or a Button that signs in
  className = '',
  children,                // the open app
  ...rest
}) {
  return (
    <div className={['es-shell', className].filter(Boolean).join(' ')} {...rest}>
      <div className="es-shell__frame">
        <div className="es-shell__rail es-ink">
          <DSLink className="es-shell__mark" href={homeHref}>{mark}</DSLink>
          <nav className="es-shell__apps" aria-label={appsLabel}>{apps}</nav>
          <div className="es-shell__account">{account}</div>
          <Scrollwork className="es-shell__close" part="bottom" tone="reverse" width={100} />
        </div>
        <div className="es-shell__main">{children}</div>
      </div>
    </div>
  );
}

function Item({ cls, current, href, onClick, children, rest }) {
  const state = current ? { 'aria-current': 'page' } : {};
  if (href != null) return <DSLink className={cls} href={href} onClick={onClick || undefined} {...state} {...rest}>{children}</DSLink>;
  return <button type="button" className={cls} onClick={onClick || undefined} {...state} {...rest}>{children}</button>;
}

// One app in the shell: a glyph over its name. It is always lit; what the
// reader may not open yet says so when they arrive.
export function ShellApp({
  icon,                    // a glyph
  label,                   // the app's name
  badge = null,            // a Badge: a count, or a dot, of what is new
  current = false,         // the app that is open
  href = null,
  onClick = null,
  className = '',
  ...rest
}) {
  return (
    <Item cls={['es-shell__app', className].filter(Boolean).join(' ')} current={current} href={href} onClick={onClick} rest={rest}>
      <span className="es-shell__glyph">{icon}{badge}</span>
      <span className="es-shell__label">{label}</span>
    </Item>
  );
}

// The reader, at the foot of the rail or the end of the head: their avatar,
// and with room their first name. It leads to their account.
export function ShellAccount({
  name,                    // the reader's name
  label = undefined,       // the word under the avatar; their first name when not given
  hue = 'b',               // the avatar's ink
  current = false,         // the account is what is open
  href = null,
  onClick = null,
  className = '',
  ...rest
}) {
  const word = label ?? String(name || '').trim().split(/\s+/)[0];
  return (
    <Item cls={['es-shell__app', 'es-shell__you', className].filter(Boolean).join(' ')} current={current} href={href} onClick={onClick}
      rest={{ 'aria-label': `Your account, ${name}`, ...rest }}>
      <Avatar name={name} hue={hue} />
      <span className="es-shell__label">{word}</span>
    </Item>
  );
}
