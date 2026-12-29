import * as React from 'react';
import { Button } from './Button.jsx';
import { Field } from './Field.jsx';
import { Sheet } from './Sheet.jsx';

// The one way from what anyone can see to what is for the people inside: a
// Sheet where the private part would be. It says what is waiting and has the
// next step on it. Someone who stopped partway through signing up finds the
// step that is left instead.
export function Door({
  title = null,            // what is waiting, as a short sentence
  signInHref = null,
  signUpHref = null,
  onSignIn = undefined,
  onSignUp = undefined,
  unfinished = false,      // signed up, but no invitation was ever entered
  onCode = undefined,      // given what was typed: an invitation's link, or its code
  problem = null,          // why the last one didn't work
  busy = false,
  className = '',
  children = null,         // a line about it
  ...rest
}) {
  const [code, setCode] = React.useState('');
  const id = React.useId();
  const cls = ['es-door', className].filter(Boolean).join(' ');

  if (unfinished) {
    const enter = (event) => {
      event.preventDefault();
      if (code.trim() && !busy && onCode) onCode(code.trim());
    };
    return (
      <Sheet className={cls} title="Finish signing up." {...rest}>
        {children != null ? <p className="es-door__line">{children}</p> : null}
        <form className="es-door__code" onSubmit={enter}>
          <Field label="Invitation link or code" autoComplete="off" autoCapitalize="none" spellCheck={false} value={code} onChange={(event) => setCode(event.target.value)}
            aria-invalid={problem != null || undefined} aria-errormessage={problem != null ? id : undefined} />
          {problem != null ? <p className="es-door__problem" id={id} role="alert">{problem}</p> : null}
          <Button type="submit" size="lg" shape="pill" block disabled={busy || !code.trim()}>Continue</Button>
        </form>
      </Sheet>
    );
  }
  return (
    <Sheet className={cls} title={title} {...rest}>
      {children != null ? <p className="es-door__line">{children}</p> : null}
      <Button className="es-door__in" size="lg" shape="pill" block href={signInHref} onClick={onSignIn}>Sign in</Button>
      <p className="es-door__new">Have an invitation? <Button variant="link" href={signUpHref} onClick={onSignUp}>Create an account</Button></p>
    </Sheet>
  );
}
