import * as React from 'react';
import { IconSearch } from './Icons.jsx';

// A round field to search a list with: a glyph and one line.
export function Search({
  label = 'Search',        // the field's accessible name
  placeholder = 'Search',
  className = '',
  style = undefined,       // onto the field as a whole, as className is
  ...rest                  // onto the input: value, onChange
}) {
  return (
    <label className={['es-search', className].filter(Boolean).join(' ')} style={style}>
      <IconSearch size={16} />
      <input type="search" aria-label={label} placeholder={placeholder} {...rest} />
    </label>
  );
}
