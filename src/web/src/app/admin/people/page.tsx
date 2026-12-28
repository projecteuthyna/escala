import type { Metadata } from 'next';
import { PEOPLE } from '../../../admin';
import { readKept, readPeople } from '../../../server/api';
import { forAdmins } from '../../../site/Admin';
import { PeopleList } from './People';

export const metadata: Metadata = { title: 'People · Admin · Inside Escala' };

export default async function PeoplePage() {
  return forAdmins(PEOPLE, PEOPLE, async () => {
    const [people, kept] = await Promise.all([readPeople(), readKept()]);
    return <PeopleList people={people} changes={kept?.changes ?? []} />;
  });
}
