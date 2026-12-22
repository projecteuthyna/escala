import type { Metadata } from 'next';
import { GoverningDocument } from '../governing';

export const metadata: Metadata = { title: 'The Declaration · Inside Escala' };

export default function DeclarationPage() {
  return <GoverningDocument slug="declaration" />;
}
