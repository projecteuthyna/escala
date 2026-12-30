import type { Metadata } from 'next';
import { ComingSoon } from '../../site/ComingSoon';

export const metadata: Metadata = { title: 'Living Here · Inside Escala' };

export default function LivingHerePage() {
  return (
    <ComingSoon name="Living Here" title="Get the most out of living at Escala." ask="What would you put in Living Here?">
      <p>There’s a lot to this building, and it can take years to learn it all. We’re going to gather it here: what the building offers, how to use it, and what your neighbors have found out along the way.</p>
      <p>Tell us what you’d like to know, or what you know that the rest of us should.</p>
    </ComingSoon>
  );
}
