import type { Metadata } from 'next';
import { GoverningDocument } from '../governing';

export const metadata: Metadata = { title: 'The Bylaws · Inside Escala' };

export default function BylawsPage() {
  return <GoverningDocument slug="bylaws" />;
}
