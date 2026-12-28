import type { Metadata } from 'next';
import { SURVEYS } from '../../../admin';
import { readOverview } from '../../../server/api';
import { forAdmins } from '../../../site/Admin';
import { SurveysView } from './Surveys';

export const metadata: Metadata = { title: 'Surveys · Admin · Inside Escala' };

export default async function AdminSurveysPage() {
  return forAdmins(SURVEYS, SURVEYS, async () => <SurveysView arrived={await readOverview()} />);
}
