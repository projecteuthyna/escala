import * as React from 'react';
import { Button } from './Button.jsx';
import { IconArrowUp } from './Icons.jsx';

// One raised sheet to write in. The writing area, a quiet line of note and the
// send mark share it; it grows with the text and sends on Ctrl or Cmd + Enter.
// With `send={false}` it is the sheet alone, for an answer that a button
// elsewhere on the page carries on. With `line` it is the line a conversation
// is written on: one round line that grows, a round send beside it, and Enter
// sends.
export function Composer({
  send: sends = true,      // false: no send mark and no shortcut; the page reads the text through onChange
  line = false,            // one round line for a conversation: Enter sends, Shift and Enter starts a new line
  onSend = null,           // (text) => void | false | Promise. The box clears unless this answers false or rejects.
  onChange = null,         // (text) => void, as the text changes
  note = null,             // the quiet line at the foot of the sheet
  sendLabel = 'Send',      // the send mark's accessible name and tooltip
  maxLength = undefined,
  rows = 3,
  disabled = false,
  defaultValue = '',
  className = '',
  ...rest                  // onto the textarea: id, placeholder, aria-label
}) {
  const [text, setText] = React.useState(defaultValue);
  const [sending, setSending] = React.useState(false);
  const area = React.useRef(null);
  const empty = text.trim() === '';
  const left = maxLength != null ? maxLength - text.length : null;
  const mac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform);

  // Grow with the text where the browser will not do it alone.
  React.useLayoutEffect(() => {
    const el = area.current;
    if (!el || (typeof CSS !== 'undefined' && CSS.supports('field-sizing', 'content'))) return;
    el.style.height = 'auto';
    el.style.height = `${el.scrollHeight + (line ? 2 : 0)}px`;
  }, [text]);

  async function send(event) {
    if (event) event.preventDefault();
    if (!sends || empty || sending || disabled) return;
    setSending(true);
    try {
      const answer = onSend ? await onSend(text.trim()) : undefined;
      if (answer !== false) setText('');
    } catch (error) {
      // The text stays where it is, for another try.
    } finally {
      setSending(false);
      if (area.current) area.current.focus();
    }
  }
  function onKeyDown(event) {
    if (!sends || event.key !== 'Enter') return;
    if (line ? !event.shiftKey && !event.nativeEvent.isComposing : event.metaKey || event.ctrlKey) send(event);
  }
  // The whole sheet is the target, not only the lines already written.
  function onPointerDown(event) {
    if (event.target.closest('button, textarea')) return;
    event.preventDefault();
    if (area.current) area.current.focus();
  }

  function onType(event) {
    setText(event.target.value);
    if (onChange) onChange(event.target.value);
  }

  const count = left != null && left <= maxLength / 10
    ? <span className={['es-composer__count', left <= 50 ? 'es-composer__count--near' : ''].filter(Boolean).join(' ')}>{left} left</span>
    : null;
  const writing = (
    <textarea {...rest} ref={area} rows={line ? 1 : rows} maxLength={maxLength} disabled={disabled}
      value={text} onChange={onType} onKeyDown={onKeyDown} />
  );

  if (line && sends) {
    return (
      <form className={['es-composer', 'es-composer--line', className].filter(Boolean).join(' ')} onSubmit={send}>
        {note != null ? <p className="es-composer__note">{note}</p> : null}
        {writing}
        <Button type="submit" variant="primary" size="lg" icon={<IconArrowUp />} label={sendLabel} disabled={empty || sending || disabled} />
      </form>
    );
  }
  // The sheet alone is not a form of its own: it sits inside the page's.
  if (!sends) {
    return (
      <div className={['es-composer', 'es-composer--plain', className].filter(Boolean).join(' ')} onPointerDown={onPointerDown}>
        {writing}
        {note != null || count ? <div className="es-composer__foot"><span className="es-composer__note">{note}</span>{count}</div> : null}
      </div>
    );
  }
  return (
    <form className={['es-composer', className].filter(Boolean).join(' ')} onSubmit={send} onPointerDown={onPointerDown}>
      {writing}
      <div className="es-composer__foot">
        <span className="es-composer__note">{note}</span>
        {count}
        {!empty ? <span className="es-composer__key" aria-hidden="true">{mac ? '⌘' : 'Ctrl'} Enter</span> : null}
        <Button type="submit" variant="primary" size="sm" icon={<IconArrowUp />} label={sendLabel} disabled={empty || sending || disabled} />
      </div>
    </form>
  );
}
