import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { PEOPLE, personHref } from '../../../../admin';
import { readKept, readPerson } from '../../../../server/api';
import { forAdmins } from '../../../../site/Admin';
import { PersonView } from './Person';

export const metadata: Metadata = { title: 'Person · Admin · Inside Escala' };

export default async function PersonPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return forAdmins(personHref(id), PEOPLE, async () => {
    const [people, kept] = await Promise.all([readPerson(id), readKept()]);
    const person = people?.everyone[0];
    if (!people || !person) notFound();
    return <PersonView person={person} directory={people.directory} asking={kept?.asking.find((a) => a.id === id)} waiting={kept?.waiting.find((w) => w.id === id)} />;
  });
}
