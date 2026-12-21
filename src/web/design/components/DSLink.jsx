'use client';

import * as React from 'react';

// DSLink — the one place DS components decide how a navigational link renders.
//
// The DS never imports a router, but a consuming app's router only intercepts
// navigation that goes through its own Link component; a raw <a href> is a
// full page load (masthead teardown, scroll loss — everything ChromeShell
// exists to prevent). So the host mounts, once, at the layout level:
//
//   <DSLinkProvider component={Link}>…the whole app…</DSLinkProvider>
//
// and every link-rendering DS component (NavRow, BillRow, Breadcrumb, Footer,
// Button…) routes internal hrefs through it. No provider → plain <a>, exactly
// as before — previews and cards work unchanged.
//
// External and pseudo hrefs NEVER go through the router component: any href
// with a protocol (https:, mailto:, tel:) or starting with '#' renders as a
// plain anchor. Routers own paths, not protocols.
//
// A link that opens a new tab wants rel="noopener" every time, so target="_blank"
// supplies it here rather than at each call site — correct by construction
// instead of correct-if-remembered. An explicit `rel` always wins.

const DSLinkContext = React.createContext(null);

export function DSLinkProvider({ component = null, children }) {
  return <DSLinkContext.Provider value={component}>{children}</DSLinkContext.Provider>;
}

const NON_ROUTABLE = /^(?:[a-z][a-z0-9+.-]*:|#)/i;

export function useDSLinkComponent() {
  return React.useContext(DSLinkContext);
}

export const DSLink = React.forwardRef(function DSLink({ href = null, target = undefined, rel = undefined, children, ...rest }, ref) {
  const C = React.useContext(DSLinkContext);
  const Tag = (!C || href == null || NON_ROUTABLE.test(href)) ? 'a' : C;
  const relOut = rel !== undefined ? rel : (target === '_blank' ? 'noopener' : undefined);
  // C is the host's router Link, set ONCE on DSLinkProvider at the layout
  // level; rendering it is not creating a component during render, so the
  // rule's stated concern (state reset on every render) cannot occur. The rule
  // keys on the value's origin (useContext) and cannot see provider-value
  // stability — a documented exception here beats scoping the rule off for the
  // whole vendored tree. Keep the directive below as the LAST line before
  // the return — a next-line disable covers only the one line after it.
  // eslint-disable-next-line react-hooks/static-components
  return <Tag ref={ref} href={href == null ? undefined : href} target={target} rel={relOut} {...rest}>{children}</Tag>;
});
