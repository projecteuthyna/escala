import type { Metadata } from 'next';
import { notFound, redirect } from 'next/navigation';
import { RULES_HREF, isRuleName, readOfficial, ruleHref } from '../../../../governance';
import { readRule, whoIsHere } from '../../../../server/api';
import { Page } from '../../../../site/Page';
import { Official } from '../../Official';

export const metadata: Metadata = { title: 'The rules · Inside Escala' };

// One rule, for the accounts allowed to see the governance section. The
// service keeps the rule itself to the same accounts, whatever this does.
export default async function RulePage({ params }: { params: Promise<{ rule: string }> }) {
  const { rule } = await params;
  if (!isRuleName(rule)) notFound();
  const me = await whoIsHere();
  if (!me) redirect(`/signin?return=${encodeURIComponent(ruleHref(rule))}`);
  if (!me.governance) notFound();
  const kept = await readRule(rule);
  if (!kept) notFound();
  return (
    <Page me={me}>
      <Official at={RULES_HREF} rule read={readOfficial(kept.html, 'A rule')} />
    </Page>
  );
}
