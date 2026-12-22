import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound, redirect } from 'next/navigation';
import { Brief, Briefs } from '../../../../design/components/index.js';
import { RULES_HREF, readRules, ruleHref } from '../../../governance';
import { readRuleList, whoIsHere } from '../../../server/api';
import { Page } from '../../../site/Page';

export const metadata: Metadata = { title: 'The rules · Inside Escala' };

// The rules in effect, each with a few lines on what it covers, for the
// accounts allowed to see the governance section. The list is kept beside
// the rules, and a rule is on it once those lines are written.
export default async function RulesPage() {
  const me = await whoIsHere();
  if (!me) redirect(`/signin?return=${encodeURIComponent(RULES_HREF)}`);
  if (!me.governance) notFound();
  const rules = readRules(await readRuleList());
  return (
    <Page me={me}>
      <main className="gov-role">
        <p className="gov-trail es-value--small"><Link href="/governance" prefetch={false}>Governance</Link> <span aria-hidden="true">/</span> The governing documents</p>
        <div className="gov-rules">
          <p className="es-eyebrow">The governing documents</p>
          <h1>The rules</h1>
          <p className="gov-lead">The rules cover daily life in the building. The Board adopts each one as a policy and can change it without a vote of the owners, but a rule has to fit within the Declaration and the Bylaws. A new or changed rule is delivered to every owner before it takes effect.</p>
          <Briefs>
            {rules.map((rule) => (
              <Brief key={rule.slug} title={rule.name} href={ruleHref(rule.slug)} link="Read the rule">{rule.blurb}</Brief>
            ))}
          </Briefs>
        </div>
      </main>
    </Page>
  );
}
