import type { Metadata } from 'next';
import { ADMIN, REPORTS } from '../../../admin';
import { readReports } from '../../../server/api';
import { forAdmins } from '../../../site/Admin';
import { Reports } from './Reports';

export const metadata: Metadata = { title: 'Reported messages · Admin · Inside Escala' };

export default async function ReportsPage() {
  return forAdmins(REPORTS, ADMIN, async () => <Reports arrived={await readReports()} />);
}
