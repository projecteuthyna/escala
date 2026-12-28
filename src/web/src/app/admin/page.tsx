import type { Metadata } from 'next';
import { ADMIN } from '../../admin';
import { readSite } from '../../server/api';
import { forAdmins } from '../../site/Admin';
import { Overview } from './Overview';

export const metadata: Metadata = { title: 'Admin · Inside Escala' };

export default async function AdminPage() {
  return forAdmins(ADMIN, ADMIN, async (now) => <Overview site={await readSite()} now={now.toISOString()} />);
}
