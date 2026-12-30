// The governance section: an owner's part in it, who does what, and the
// documents the Association is governed by.

import MarkdownIt from 'markdown-it';

/** The pages under Who does what, in the order the owners, the Board and the company stand to each other. */
export const ROLES = [
  { slug: 'association', name: 'The Association' },
  { slug: 'board', name: 'The Board' },
  { slug: 'management-company', name: 'The management company' },
] as const;

export type RoleSlug = (typeof ROLES)[number]['slug'];

/** Our own pages, in the order they are listed: an owner's part first, then who does what. */
export const PAGES = [{ slug: 'your-part', name: 'Your part in it' }, ...ROLES] as const;

export type PageSlug = (typeof PAGES)[number]['slug'];

export const isPage = (slug: string): slug is PageSlug => PAGES.some((page) => page.slug === slug);

/** Where the reference pages begin. */
export const HOW_HREF = '/governance/how-it-works';

/** Where one of our own pages is. */
export const pageHref = (slug: PageSlug): string => `/governance/${slug}`;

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

/** The governing documents that are each one document, by the name each has in its address. */
export const DOCUMENTS = [
  { slug: 'declaration', name: 'The Declaration' },
  { slug: 'bylaws', name: 'The Bylaws' },
] as const;

export type DocumentSlug = (typeof DOCUMENTS)[number]['slug'];

export const documentHref = (slug: DocumentSlug): string => `/governance/${slug}`;

/** Where the list of rules is, and where one rule is. */
export const RULES_HREF = '/governance/rules';
export const ruleHref = (slug: string): string => `${RULES_HREF}/${slug}`;

/** A rule's name in its address: lower-case letters, digits and hyphens. */
export const isRuleName = (slug: string): boolean => /^[a-z0-9-]{1,80}$/.test(slug);

/** The governing documents, in the order each has to fit within the one before it. */
export const GOVERNING = [
  ...DOCUMENTS.map((each) => ({ href: documentHref(each.slug), label: each.name })),
  { href: RULES_HREF, label: 'The rules' },
];

/** A rule in the list: its name, and a few lines on what it covers. */
export interface Rule { slug: string; name: string; blurb: string }

/** The rules as the list is kept, leaving out any entry that isn't whole. */
export function readRules(kept: unknown): Rule[] {
  const rules = (kept as { rules?: unknown } | null)?.rules;
  if (!Array.isArray(rules)) return [];
  return rules.flatMap((each): Rule[] => {
    const { slug, name, blurb } = (each ?? {}) as Record<string, unknown>;
    return typeof slug === 'string' && isRuleName(slug) && typeof name === 'string' && name.trim() !== '' && typeof blurb === 'string' && blurb.trim() !== ''
      ? [{ slug, name, blurb }]
      : [];
  });
}

/** One thing in the overview: its name, a few lines on it, and the way to its page where it has one. */
export interface Part { label: string | null; title: string; about: string; href: string | null; link: string | null }

/** The overview, How it works: its opening, and its sections in order. */
export interface HowItWorks {
  title: string;
  lead: string;
  sections: Array<{ id: string; title: string; note: string | null; href: string | null; link: string | null; briefs: Part[] }>;
}

const said = (kept: unknown): string | null => (typeof kept === 'string' && kept.trim() !== '' ? kept : null);

/** A link and its words: to a page of this section or out to a secure address, or none unless both are there. */
function way(kept: Record<string, unknown>): { href: string | null; link: string | null } {
  const href = said(kept.href);
  const link = said(kept.link);
  return href && link && /^(\/governance\/[a-z0-9/-]+|https:\/\/\S+)$/.test(href) ? { href, link } : { href: null, link: null };
}

const each = (kept: unknown): Array<Record<string, unknown>> => (Array.isArray(kept) ? kept.map((one) => (one ?? {}) as Record<string, unknown>) : []);

/** The overview as it is kept, leaving out any part that isn't whole, or null where it has no opening. */
export function readHowItWorks(kept: unknown): HowItWorks | null {
  const overview = (kept ?? {}) as Record<string, unknown>;
  const title = said(overview.title);
  const lead = said(overview.lead);
  if (!title || !lead) return null;
  return {
    title,
    lead,
    sections: each(overview.sections).flatMap((section) => {
      const id = said(section.id);
      const name = said(section.title);
      const briefs = each(section.briefs).flatMap((one): Part[] => {
        const called = said(one.title);
        const about = said(one.about);
        return called && about ? [{ label: said(one.label), title: called, about, ...way(one) }] : [];
      });
      return id && /^[a-z][a-z-]*$/.test(id) && name && briefs.length > 0 ? [{ id, title: name, note: said(section.note), ...way(section), briefs }] : [];
    }),
  };
}

// An Association document is kept as HTML in a small form: an article that
// says what the document is, holding sections, headings, paragraphs, lists
// and tables. Only that form is shown as it is. Anything else written into a
// document is shown as text, not run.
const ELEMENTS = new Set(['section', 'h2', 'h3', 'h4', 'h5', 'p', 'span', 'ul', 'ol', 'li', 'table', 'thead', 'tbody', 'tr', 'th', 'td', 'em', 'strong']);
const KINDS = new Set(['article', 'exhibit', 'recitals', 'provision', 'item', 'part']);
const CLASSES = new Set(['num', 'note']);
const TAG = /<(\/?)([a-zA-Z][a-zA-Z0-9]*)((?:\s+[a-zA-Z][a-zA-Z0-9-]*(?:\s*=\s*"[^"]*")?)*)\s*>/g;
const ATTRIBUTE = /([a-zA-Z][a-zA-Z0-9-]*)(?:\s*=\s*"([^"]*)")?/g;
const ENTITY = /&(?:#\d{1,7}|#x[0-9a-fA-F]{1,6}|[a-zA-Z][a-zA-Z0-9]{1,31});/y;

/** Text as it is kept, with its character references left alone and everything else that could start a tag made plain. */
function text(kept: string): string {
  let out = '';
  for (let at = 0; at < kept.length; at += 1) {
    const c = kept[at]!;
    if (c === '<') out += '&lt;';
    else if (c === '>') out += '&gt;';
    else if (c === '"') out += '&quot;';
    else if (c === '&') {
      ENTITY.lastIndex = at;
      out += ENTITY.test(kept) ? '&' : '&amp;';
    } else out += c;
  }
  return out;
}

const NAMED: Record<string, string> = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: '\u00a0', rsquo: '\u2019', lsquo: '\u2018', rdquo: '\u201d', ldquo: '\u201c', mdash: '\u2014', ndash: '\u2013' };

/** A value as a person reads it: its character references turned into the characters they stand for. */
const plain = (kept: string): string => kept
  .replace(/&#(\d{1,7});/g, (_, n: string) => String.fromCodePoint(Number(n)))
  .replace(/&#x([0-9a-fA-F]{1,6});/g, (_, n: string) => String.fromCodePoint(parseInt(n, 16)))
  .replace(/&([a-zA-Z]+);/g, (whole, name: string) => NAMED[name] ?? whole);

function attributes(kept: string): Map<string, string> {
  const found = new Map<string, string>();
  for (const [, name, value] of kept.matchAll(ATTRIBUTE)) found.set(name!.toLowerCase(), value ?? '');
  return found;
}

/** A date as the documents give it, 2024-08-17, as a reader would write it. */
function day(kept: string): string | null {
  const parts = /^(\d{4})-(\d{2})-(\d{2})$/.exec(kept);
  if (!parts) return null;
  const date = new Date(Date.UTC(Number(parts[1]), Number(parts[2]) - 1, Number(parts[3])));
  return Number.isNaN(date.getTime()) ? null : date.toLocaleDateString('en-US', { year: 'numeric', month: 'long', day: 'numeric', timeZone: 'UTC' });
}

export interface Official {
  title: string;
  /** When it took effect and which revision it is, where the document says. */
  meta: string | null;
  html: string;
  /** Its articles and exhibits, for a document that has them. */
  parts: Array<{ id: string; label: string }>;
}

/** An Association document as it is shown. */
export function readOfficial(source: string, fallbackTitle: string): Official {
  let title = fallbackTitle;
  let meta: string | null = null;
  let html = '';
  const open: string[] = [];
  const parts: Official['parts'] = [];
  let part: string | null = null;      // the article or exhibit whose heading is awaited
  let heading: string | null = null;   // that heading's words, while it is being read
  let last = 0;

  const words = (kept: string) => {
    const shown = text(kept);
    html += shown;
    if (heading !== null) heading += shown;
  };

  for (const found of source.matchAll(TAG)) {
    words(source.slice(last, found.index));
    last = found.index + found[0].length;
    const closing = found[1] === '/';
    const name = found[2]!.toLowerCase();

    if (name === 'article') {
      if (!closing) {
        const said = attributes(found[3] ?? '');
        if (said.get('data-title')?.trim()) title = plain(said.get('data-title')!).trim();
        const effective = day(said.get('data-effective') ?? '');
        const revision = said.get('data-revision')?.trim();
        const lines = [effective ? `In effect ${effective}` : null, revision ? `Revision ${plain(revision)}` : null, said.has('data-amended-by') ? 'As amended' : null];
        meta = lines.filter(Boolean).join(' \u00b7 ') || null;
      }
      continue;
    }
    if (!ELEMENTS.has(name)) {
      words(found[0]);
      continue;
    }
    if (closing) {
      // A closing tag closes what is open, or it is left out.
      if (open[open.length - 1] !== name) continue;
      open.pop();
      html += `</${name}>`;
      if (name === 'h2' && heading !== null && part !== null) {
        parts.push({ id: part, label: plain(heading.replace(/<[^>]*>/g, '')).replace(/\s+/g, ' ').trim() });
        part = null;
      }
      if (name === 'h2') heading = null;
      continue;
    }
    const said = attributes(found[3] ?? '');
    let shown = `<${name}`;
    const id = said.get('id');
    if (id && /^[A-Za-z][A-Za-z0-9._-]{0,63}$/.test(id)) shown += ` id="${id}"`;
    const cls = said.get('class');
    if (cls && CLASSES.has(cls)) shown += ` class="${cls}"`;
    if (name === 'section') {
      const kind = said.get('data-kind');
      if (kind && KINDS.has(kind)) shown += ` data-kind="${kind}"`;
      if (said.has('data-amended-by')) shown += ' data-amended';
      if ((kind === 'article' || kind === 'exhibit') && shown.includes(' id="')) part = id!;
    }
    html += `${shown}>`;
    open.push(name);
    if (name === 'h2' && part !== null) heading = '';
  }
  words(source.slice(last));
  while (open.length > 0) html += `</${open.pop()}>`;
  return { title, meta, html, parts };
}
