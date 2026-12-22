// The governance section: how Escala is governed, and who does what.

import MarkdownIt from 'markdown-it';

/** The pages under Who does what, in the order the owners, the Board and the company stand to each other. */
export const ROLES = [
  { slug: 'association', name: 'The Association' },
  { slug: 'board', name: 'The Board' },
  { slug: 'management-company', name: 'The management company' },
] as const;

export type RoleSlug = (typeof ROLES)[number]['slug'];

export const isRole = (slug: string): slug is RoleSlug => ROLES.some((role) => role.slug === slug);

/** Where a role's page is. */
export const roleHref = (slug: RoleSlug): string => `/governance/${slug}`;

// A page is kept as Markdown. Any HTML written into it is shown as text, not run.
const markdown = new MarkdownIt({ html: false, typographer: true });

/**
 * A page as it is shown: its title, which is its first heading where that is
 * a top-level one, and the rest as HTML.
 */
export function readPage(source: string, fallbackTitle: string): { title: string; html: string } {
  const tokens = markdown.parse(source, {});
  const titled = tokens[0]?.type === 'heading_open' && tokens[0].tag === 'h1' && tokens[1]?.type === 'inline';
  return {
    title: titled ? tokens[1]!.content.trim() || fallbackTitle : fallbackTitle,
    html: markdown.renderer.render(titled ? tokens.slice(3) : tokens, markdown.options, {}),
  };
}
