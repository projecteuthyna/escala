// The pages about the site itself: what it is, the terms, privacy and
// accessibility. Their words are in text/, one Markdown file for each.

export const OURS = [
  { slug: 'about', name: 'About', meta: null },
  { slug: 'terms', name: 'Terms', meta: 'Effective December 27, 2026 · Version 1.0' },
  { slug: 'privacy', name: 'Privacy', meta: 'Effective December 29, 2026 · Version 1.2' },
  { slug: 'accessibility', name: 'Accessibility', meta: 'Last updated December 27, 2026' },
] as const;

export type OurSlug = (typeof OURS)[number]['slug'];

export const ourHref = (slug: OurSlug): string => `/${slug}`;
