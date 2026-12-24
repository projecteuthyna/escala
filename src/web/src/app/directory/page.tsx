import type { Metadata } from 'next';
import { readDirectory } from '../../server/api';
import { forMembers } from '../../site/members';
import { Directory } from './Directory';

export const metadata: Metadata = { title: 'Directory · Inside Escala' };

// The members who chose to be listed, for members.
export default async function DirectoryPage() {
  return forMembers('/directory', 'the directory', (me) => me.directory, async () => <Directory arrived={await readDirectory()} />, false,
    'Find your neighbors at Escala.');
}
