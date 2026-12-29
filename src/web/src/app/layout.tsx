import type { Metadata, Viewport } from 'next';
import type { ReactNode } from 'react';
import { Links } from '../site/Links';
import './styles.css';

export const metadata: Metadata = {
  metadataBase: new URL('https://insideescala.com'),
  title: 'Inside Escala',
  robots: { index: false },
};
export const viewport: Viewport = { width: 'device-width', initialScale: 1 };

export default function Layout({ children }: { children: ReactNode }) {
  return (
    <html lang="en" data-theme="light">
      <body>
        <Links>{children}</Links>
      </body>
    </html>
  );
}
