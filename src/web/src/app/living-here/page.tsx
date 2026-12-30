import type { Metadata } from 'next';
import { ComingSoon } from '../../site/ComingSoon';

export const metadata: Metadata = { title: 'Living Here · Inside Escala' };

export default function LivingHerePage() {
  return <ComingSoon app="living-here" name="Living Here" />;
}
