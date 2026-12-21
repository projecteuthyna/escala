// Says the site is serving, which version it was built from, and which
// version of the .NET service beside it answers. The deploy waits on this.
import { apiVersion } from '../../server/api';

export const dynamic = 'force-dynamic';

export async function GET(): Promise<Response> {
  const api = await apiVersion();
  return Response.json(
    { status: api === null ? 'api-unreachable' : 'ok', version: process.env.VERSION ?? 'dev', api },
    { status: api === null ? 503 : 200, headers: { 'cache-control': 'no-store' } },
  );
}
