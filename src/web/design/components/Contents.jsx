import * as React from 'react';
import { DSLink } from './DSLink.jsx';

// A contents list: the parts of the thing beside it, one under another, each a
// link. A document's articles and sections, or the pages of a part of the
// site. Two levels at most; the part being read is marked, and so is the
// entry above it. Lies flat, with no frame and no rule beside it.
function Entries({ items, current }) {
  return (
    <ul>
      {items.map((item) => {
        const here = current != null && item.href === current;
        const holds = current != null && (item.items || []).some((inner) => inner.href === current);
        return (
          <li key={item.href}>
            <DSLink href={item.href} aria-current={here ? 'true' : undefined} data-holds={holds ? '' : undefined}>{item.label}</DSLink>
            {item.items && item.items.length > 0 ? <Entries items={item.items} current={current} /> : null}
          </li>
        );
      })}
    </ul>
  );
}

export function Contents({
  title = 'Contents',      // the eyebrow over the list, and the list's accessible name
  items,                   // [{ href, label, items }]: the entries, each with the entries under it
  current = null,          // the href of the part being read
  className = '',
  children,                // what follows the list, under a rule: what the reader can do with the thing
  ...rest
}) {
  const id = React.useId();
  return (
    <nav className={['es-contents', className].filter(Boolean).join(' ')} aria-labelledby={id} {...rest}>
      <p className="es-contents__title" id={id}>{title}</p>
      <Entries items={items} current={current} />
      {children != null ? <div className="es-contents__foot">{children}</div> : null}
    </nav>
  );
}
