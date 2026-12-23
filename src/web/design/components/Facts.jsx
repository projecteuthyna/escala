import * as React from 'react';

// What is known about one thing, as names and values: a quiet name in a
// narrow column, its value beside it, a hairline over each pair.
export function Facts({
  facts = [],              // [{ label, value }]
  className = '',
  ...rest
}) {
  return (
    <dl className={['es-facts', className].filter(Boolean).join(' ')} {...rest}>
      {facts.map(({ label, value }, at) => (
        <div key={at}><dt>{label}</dt><dd>{value}</dd></div>
      ))}
    </dl>
  );
}
