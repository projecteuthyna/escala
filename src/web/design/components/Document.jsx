import * as React from 'react';
import { Ornament } from './Ornament.jsx';

// A document: a thing laid on the marble to be read, in one column, in the
// reading face. The head names it: what kind of document it is, its title,
// the values that identify it, and a note on where the text comes from. The
// body is the document's own text, and takes the elements markdown yields:
// headings, paragraphs, lists, quotations, tables, rules, links, images and
// footnotes. The ornament closes it. Lies flat.
export function Document({
  kind = null,              // what kind of document it is: the eyebrow over the title
  title,
  meta = null,              // the values that identify it: a date, a version, a count
  note = null,              // where the text comes from, in the reading italic
  html = null,              // the body as a string of HTML already made safe; otherwise children
  end = true,               // close the document with the ornament
  as: Tag = 'article',
  className = '',
  children,
  ...rest
}) {
  const body = html != null
    ? <div className="es-document__body" dangerouslySetInnerHTML={{ __html: html }} />
    : <div className="es-document__body">{children}</div>;
  return (
    <Tag className={['es-document', className].filter(Boolean).join(' ')} {...rest}>
      <header className="es-document__head">
        {kind != null ? <p className="es-document__kind">{kind}</p> : null}
        <h1 className="es-document__title">{title}</h1>
        {meta != null ? <p className="es-document__meta">{meta}</p> : null}
        {note != null ? <p className="es-document__note">{note}</p> : null}
      </header>
      {body}
      {end ? <div className="es-document__end"><Ornament /></div> : null}
    </Tag>
  );
}
