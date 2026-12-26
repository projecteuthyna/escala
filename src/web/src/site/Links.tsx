'use client';

// How the design system's components follow a link to another of the site's
// pages: through the router, so the page changes without being loaded again.

import NextLink from 'next/link';
import { type ComponentProps, type ReactNode, forwardRef } from 'react';
// Named by its own file: the components' type declarations leave the provider out.
import { DSLinkProvider } from '../../design/components/DSLink.jsx';

/** The paths the .NET service answers, not a page here: the browser has to go to them itself. */
const SERVED_ELSEWHERE = /^\/(signin|signout|api)([/?]|$)/;

const SiteLink = forwardRef<HTMLAnchorElement, ComponentProps<'a'> & { href: string }>(function SiteLink({ href, ...rest }, ref) {
  return SERVED_ELSEWHERE.test(href) ? <a ref={ref} href={href} {...rest} /> : <NextLink ref={ref} href={href} prefetch={false} {...rest} />;
});

// The provider is plain JavaScript, so its types are stated here.
const Provider = DSLinkProvider as unknown as (props: { component: typeof SiteLink; children: ReactNode }) => ReactNode;

export function Links({ children }: { children: ReactNode }) {
  return <Provider component={SiteLink}>{children}</Provider>;
}
