// The pages about the site itself, as they are kept.
import { existsSync, readFileSync } from 'node:fs';
import { expect, test } from 'vitest';
import { readPage } from './governance';
import { OURS } from './ours';

const kept = (slug: string): string => readFileSync(`text/${slug}.md`, 'utf8');

test.each(OURS.map((each) => each.slug))('%s has its words, its address and nothing left to fill in', (slug) => {
  const { title, html } = readPage(kept(slug), '');
  expect(title).not.toBe('');
  expect(html).not.toMatch(/\[[^\]]*\]/);
  expect(existsSync(`src/app/${slug}/page.tsx`)).toBe(true);
});

test.each(['terms', 'privacy'] as const)('the date and version at the head of %s are the last in its history', (slug) => {
  const last = kept(slug).trim().split('\n').at(-1)!.split('|').map((cell) => cell.trim());
  expect(OURS.find((each) => each.slug === slug)!.meta).toBe(`Effective ${last[2]} · Version ${last[1]}`);
});
