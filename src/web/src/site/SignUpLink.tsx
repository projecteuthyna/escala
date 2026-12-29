'use client';

// The link that lets a neighbor sign up, offered where someone looked for
// them and didn't find them. The rest of inviting is on its own page.

import { useState } from 'react';
import { IconPlus } from '../../design/components/Icons.jsx';
import { read } from '../api';
import { Button, Row } from '../../design/components/index.js';
import { type SignUpLink, joinPath } from '../membership';

/** The link once it has been asked for, and the way to ask. */
function useSignUpLink() {
  const [link, setLink] = useState<SignUpLink | null>(null);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  async function get(): Promise<void> {
    if (busy) return;
    setBusy(true);
    const made = await read<SignUpLink>('/api/membership/link');
    setLink(made);
    setFailed(!made);
    setBusy(false);
  }
  return { link, busy, failed, get };
}

const NoLink = () => <p className="link-failed" role="alert">Your invitation didn’t open just now. Try again in a minute.</p>;

/** The link, ready to copy. `then` is what can be done once they are here. */
function LinkToSend({ link, then }: { link: SignUpLink; then: string }) {
  const [copied, setCopied] = useState(false);
  const address = `${window.location.origin}${joinPath(link.code)}`;
  return (
    <div>
      <div className="link">
        <span>{address.replace(/^https?:\/\//, '').slice(0, -link.code.length)}<wbr /><span className="link-code">{link.code}</span></span>
        <Button shape="pill" autoFocus onClick={() => void navigator.clipboard.writeText(address).then(() => setCopied(true), () => setCopied(false))}>{copied ? 'Copied' : 'Copy'}</Button>
      </div>
      <p className="link-line" role="status">Send it to a neighbor so they can join. {then}</p>
    </div>
  );
}

/** The last row where neighbors are looked for: a link for one who isn't here yet. */
export function NotHereYet({ then }: { then: string }) {
  const { link, failed, get } = useSignUpLink();
  if (link) return <div className="link-in-list"><LinkToSend link={link} then={then} /></div>;
  return (
    <>
      <Row leading={<span className="msg-new"><IconPlus /></span>} title="Don’t see them?" wrap line="They may not have joined, or may have Messages off. Invite a neighbor." onClick={() => void get()} />
      {failed ? <NoLink /> : null}
    </>
  );
}
