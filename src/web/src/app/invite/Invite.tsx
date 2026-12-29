'use client';

// A member's invitation: a message with their link in it, ready to share or copy, what
// whoever opens it will see, and whether it says who it is from.

import { useEffect, useState } from 'react';
import { send } from '../../api';
import { type SignUpLink, WHY_JOIN, invitedBy, joinPath } from '../../membership';
import { ask } from '../../messages';
import { Band, Button, Opening, Page as Front, Scrollwork, Sheet, Switch } from '../../../design/components/index.js';
import { Confirm } from '../../site/Confirm';

const NUMBERS = ['', 'One', 'Two', 'Three', 'Four', 'Five', 'Six', 'Seven', 'Eight', 'Nine'];
const joined = (n: number): string => `${NUMBERS[n] ?? n} ${n === 1 ? 'neighbor has' : 'neighbors have'} joined with your invitation.`;

const SAYS = 'Come join me on Inside Escala. It’s a place for neighbors to get to know each other, swap recommendations, and hear what’s going on in the building. Here’s your invitation:';

/** What a neighbor finds when they open the link. */
function Preview({ by }: { by: string }) {
  return (
    <section className="see" aria-labelledby="see">
      <h2 id="see">What they’ll see</h2>
      <div className="see-ground es-cobalt">
        <div className="in-card es-marble">
          <Scrollwork part="top" tone="cobalt" width={168} />
          <p className="see-title">{invitedBy(by)}</p>
          <p className="in-line">{WHY_JOIN}</p>
          <span className="see-btn" aria-hidden="true">Create an account</span>
        </div>
      </div>
    </section>
  );
}

function Yours({ arrived, onNamed }: { arrived: SignUpLink; onNamed: (by: string) => void }) {
  const [link, setLink] = useState(arrived);
  const [origin, setOrigin] = useState('https://insideescala.com');
  const [copied, setCopied] = useState<'message' | 'link' | null>(null);
  const [problem, setProblem] = useState('');
  const [turning, setTurning] = useState(false);
  const [replacing, setReplacing] = useState(false);
  const [shares, setShares] = useState(false);
  useEffect(() => {
    setOrigin(window.location.origin);
    setShares(typeof navigator.share === 'function');
  }, []);
  useEffect(() => {
    if (!copied) return;
    const wait = setTimeout(() => setCopied(null), 2000);
    return () => clearTimeout(wait);
  }, [copied]);
  const address = `${origin}${joinPath(link.code)}`;

  async function copy(what: 'message' | 'link'): Promise<void> {
    setProblem('');
    try {
      await navigator.clipboard.writeText(what === 'link' ? address : `${SAYS} ${address}`);
      setCopied(what);
    } catch {
      setProblem('That didn’t copy. Select the message above and copy it yourself.');
    }
  }
  /** Opens the device's own way to send something. The link goes by itself, so the app it lands in shows its card. */
  async function share(): Promise<void> {
    setProblem('');
    try {
      await navigator.share({ text: SAYS, url: address });
    } catch (failure) {
      // Closing it without sending is nothing gone wrong.
      if ((failure as Error).name !== 'AbortError') setProblem('That didn’t open. Copy the message and send it yourself.');
    }
  }
  async function name(named: boolean): Promise<void> {
    if (turning) return;
    setTurning(true);
    setProblem('');
    const status = await send('/api/membership/link/named', { on: named });
    setTurning(false);
    if (status !== null) return setProblem('That didn’t go through. Try again in a moment.');
    setLink({ ...link, named });
    onNamed(named ? link.name : '');
  }
  async function replace(): Promise<boolean> {
    const made = await ask<SignUpLink>('/api/membership/link/new', {});
    if (!made) return false;
    setLink(made);
    setCopied(null);
    setReplacing(false);
    return true;
  }

  return (
    <>
      <Sheet title="Your invitation">
        <p className="yours-says">{SAYS} <b>{address.replace(/^https?:\/\//, '')}</b></p>
        <div className="yours-do">
          {shares ? <Button size="lg" shape="pill" onClick={() => void share()}>Share</Button> : null}
          <Button size="lg" shape="pill" variant={shares ? 'secondary' : 'primary'} onClick={() => void copy('message')}>{copied === 'message' ? 'Copied' : 'Copy message'}</Button>
          <Button size="lg" shape="pill" variant="secondary" onClick={() => void copy('link')}>{copied === 'link' ? 'Copied' : 'Copy link only'}</Button>
        </div>
        {problem ? <p className="yours-problem" role="alert">{problem}</p> : null}
        {link.name ? (
          <Switch className="yours-name" label="Show my name" checked={link.named} onChange={(next) => void name(next)}
            line={link.named ? `Anyone with your link will see that it’s from ${link.name}.` : 'It will say it’s from a neighbor.'} />
        ) : null}
      </Sheet>
      {link.joined > 0 ? <p className="yours-count">{joined(link.joined)}</p> : null}
      <p className="yours-new">Sent it to the wrong person? <Button variant="link" onClick={() => setReplacing(true)}>Make a new link</Button> and this one stops working.</p>
      <Confirm open={replacing} title="Make a new link?" keep="Keep this one" act="Make a new link" tone="primary"
        failure="That didn’t go through. Try again in a moment." onAct={replace} onClose={() => setReplacing(false)}>
        <p>The link you have now stops working for everyone you’ve sent it to. Neighbors who have already joined stay.</p>
      </Confirm>
    </>
  );
}

/** `arrived` is null when the service didn't answer. */
export function Invite({ arrived }: { arrived: SignUpLink | null }) {
  const [by, setBy] = useState(arrived?.named ? arrived.name : '');
  return (
    <>
      <Band className="invite-band" title="Invite a neighbor" />
      <Front className="front invite" aside={arrived ? <Preview by={by} /> : null}
        opening={<Opening title="Who should be here?">Inside Escala grows by invitation, one neighbor to another. Send yours to anyone in the building you’d like to see here.</Opening>}>
        {arrived ? <Yours arrived={arrived} onNamed={setBy} /> : <p role="status">Your invitation didn’t open just now. Try again in a minute.</p>}
      </Front>
    </>
  );
}
