'use client';

// Asking people what they would like to see. On a page with nothing to read
// yet the box is open. On any other it is one line at the page's end, which
// opens the same box in place. A note says which page it was written on.

import { usePathname } from 'next/navigation';
import { type ReactNode, useId, useState } from 'react';
import { Composer, Sheet } from '../../design/components/index.js';
import { send } from '../api';
import { IconLightbulb } from './Icons';

/** Where a note is written, on whatever sheet it is given. With no `page` the note is the home page's. */
export function NoteBox({ id, page, ...rest }: { id: string; page?: string; 'aria-labelledby'?: string; autoFocus?: boolean }) {
  const [sent, setSent] = useState(false);
  const [problem, setProblem] = useState('');

  /** A note that didn't go in stays in the box. */
  async function post(text: string): Promise<boolean> {
    const status = await send('/api/notes', { note: text, page });
    setSent(status === null);
    setProblem(status === null ? '' : status === 429 ? 'The box has had a lot from here today. Try again tomorrow.' : 'Your note didn’t go through. Try again in a moment.');
    return status === null;
  }

  return (
    <>
      <Composer
        id={id} maxLength={4000} placeholder="Write a note." onSend={post} onChange={() => { setProblem(''); setSent(false); }} {...rest}
        note={<span role="status" className={sent ? 'home-sent' : undefined}>{sent ? 'Your note is in.' : 'We don’t keep your name with your note. To stay anonymous, leave out your name and unit.'}</span>}
      />
      {problem ? <p className="home-failed" role="alert">{problem}</p> : null}
    </>
  );
}

const Asked = ({ id, children }: { id?: string; children: ReactNode }) => <span className="ask-mark" id={id}><IconLightbulb size={20} />{children}</span>;

/** The box, open, for a page that is there to ask. */
export function Feedback({ ask }: { ask: string }) {
  const page = usePathname();
  const id = useId();
  return (
    <Sheet as="div" className="home-box es-marble" title={<Asked id={id}>{ask}</Asked>}>
      <NoteBox id="feedback" page={page} aria-labelledby={id} />
    </Sheet>
  );
}

/** The box opens at the foot of the window, so all of it is brought into view, send mark and all. */
const intoView = (box: HTMLDivElement | null): void => box?.scrollIntoView?.({ block: 'end' });

/** The line at the end of a page that has something to read. */
export function FeedbackLine() {
  const page = usePathname();
  const id = useId();
  const [open, setOpen] = useState(false);
  return (
    <section className="ask-line" aria-labelledby={id}>
      <div className="ask-line__in">
        <button type="button" aria-expanded={open} onClick={() => setOpen(!open)}><Asked id={id}>What else would you like to see here?</Asked></button>
        {open ? (
          <div ref={intoView}>
            <Sheet as="div" className="home-box es-marble"><NoteBox id="feedback" page={page} aria-labelledby={id} autoFocus /></Sheet>
          </div>
        ) : null}
      </div>
    </section>
  );
}
