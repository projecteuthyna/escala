import * as React from 'react';
import { Button } from './Button.jsx';
import { IconArrowRight } from './Icons.jsx';

// One question, answered in one line. The question is the page's own words
// above it; this is the line to answer on, with a round send mark at its end.
// The placeholder says what to write. What is written stays in place while it
// is sent and after, since the page moves on when the answer lands.
export function Ask({
  onSend = null,           // (text) => void | Promise. The line is held while the promise is pending.
  onChange = null,         // (text) => void, as the text changes
  sendLabel = 'Send',      // the send mark's accessible name and tooltip
  maxLength = 200,
  disabled = false,
  defaultValue = '',
  className = '',
  ...rest                  // onto the input: id, placeholder, aria-label, autoFocus
}) {
  const [text, setText] = React.useState(defaultValue);
  const [sending, setSending] = React.useState(false);
  const empty = text.trim() === '';

  async function send(event) {
    event.preventDefault();
    if (empty || sending || disabled) return;
    setSending(true);
    try {
      if (onSend) await onSend(text.trim());
    } catch (error) {
      // The answer stays where it is, for another try.
    } finally {
      setSending(false);
    }
  }
  function onType(event) {
    setText(event.target.value);
    if (onChange) onChange(event.target.value);
  }

  return (
    <form className={['es-ask', className].filter(Boolean).join(' ')} onSubmit={send}>
      <input type="text" autoComplete="off" aria-label={rest.placeholder} {...rest} maxLength={maxLength} disabled={disabled}
        value={text} onChange={onType} />
      <Button type="submit" variant="primary" icon={<IconArrowRight />} label={sendLabel} disabled={empty || sending || disabled} />
    </form>
  );
}
