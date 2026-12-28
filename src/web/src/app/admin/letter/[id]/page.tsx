import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { Ornament } from '../../../../../design/components/index.js';
import { PEOPLE, personHref } from '../../../../admin';
import { longDay, spaced } from '../../../../membership';
import { readKept } from '../../../../server/api';
import { forAdmins } from '../../../../site/Admin';
import { Print } from './Print';

export const metadata: Metadata = { title: 'Letter · Inside Escala' };

// The letter that goes in the envelope at the front desk: who it is for, and their code.
export default async function LetterPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return forAdmins(personHref(id), PEOPLE, async () => {
    const waiting = (await readKept())?.waiting.find((w) => w.id === id && w.way === 'desk');
    if (!waiting) notFound();
    return (
      <main className="letter">
        <Print id={id} />
        <article className="letter-paper">
          <img src="/assets/brand/wordmark-small-ink.svg" alt="Inside Escala" width={132} height={44} />
          <Ornament />
          <p className="letter-to">{waiting.wrote}</p>
          <p>You asked to join Inside Escala. Sign in at insideescala.com and enter this code to finish.</p>
          <p className="letter-code">{spaced(waiting.code)}</p>
          <p className="es-value--small">Expires {longDay(waiting.expiresOn)}, {waiting.expiresOn.slice(0, 4)}</p>
          <p className="letter-foot">Inside Escala is operated by Project Euthyna, Inc. It is not run by the Association or its management company.</p>
        </article>
      </main>
    );
  }, true);
}
