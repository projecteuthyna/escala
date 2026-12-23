import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { RULES_HREF, isRuleName, readOfficial, ruleHref } from '../../../../governance';
import { readRule, whoIsHere } from '../../../../server/api';
import { Page } from '../../../../site/Page';
import { Official } from '../../Official';

export const metadata: Metadata = { title: 'The rules · Inside Escala' };

// One rule, for everyone.
export default async function RulePage({ params }: { params: Promise<{ rule: string }> }) {
  const { rule } = await params;
  if (!isRuleName(rule)) notFound();
  const me = await whoIsHere();
  const kept = await readRule(rule);
  if (!kept) notFound();
  return (
    <Page me={me}>
      <Official at={RULES_HREF} rule read={readOfficial(kept.html, 'A rule')} />
    </Page>
  );
}
