import * as React from 'react';
import { DSLink } from './DSLink.jsx';
import { IconChevronRight } from './Icons.jsx';

// Ways on from a page, each a raised row that leads to a page of its own.
// A row has a title, a line under it and a chevron at its end. Nothing is
// picked and nothing changes in place: choosing a row is going somewhere.
export function Choices({
  choices = [],            // [{ title, line, href, onClick }]
  label = undefined,       // the group's accessible name, when no heading names it
  className = '',
  ...rest
}) {
  return (
    <div className={['es-choices', className].filter(Boolean).join(' ')} role="group" aria-label={label} {...rest}>
      {choices.map(({ title, line = null, href = null, onClick = undefined }, at) => {
        const inside = (
          <>
            <span className="es-choices__words">
              <span className="es-choices__title">{title}</span>
              {line != null ? <span className="es-choices__line">{line}</span> : null}
            </span>
            <IconChevronRight />
          </>
        );
        return href != null
          ? <DSLink key={at} className="es-choices__choice" href={href} onClick={onClick}>{inside}</DSLink>
          : <button key={at} type="button" className="es-choices__choice" onClick={onClick}>{inside}</button>;
      })}
    </div>
  );
}
