// Writes what the app takes from the design system as the site has it in
// src/web/design: the glyphs, as template images in the asset catalog, and the
// colors, in Design/Palette.swift. Neither is edited by hand. Run it after the
// site's copy of the design system changes:
//
//   node ios/sync-design.mjs

import { mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const web = join(here, '..', 'src', 'web');

// The glyphs: the design system's, and the ones the site draws beside them.
const kebab = (name) => name.replace(/^Icon/, '').replace(/([a-z0-9])([A-Z])/g, '$1-$2').toLowerCase();
const attributes = (inner) => inner.replace(/\s*\n\s*/g, '').replace(/strokeWidth/g, 'stroke-width').replace(/strokeLinecap/g, 'stroke-linecap').replace(/strokeLinejoin/g, 'stroke-linejoin');
const glyphs = new Map();
for (const [file, pattern] of [
  ['design/components/Icons.jsx', /export function (Icon\w+)\(p\) \{ return <Glyph \{\.\.\.p\}>(.*?)<\/Glyph>; \}/gs],
  ['src/site/Icons.tsx', /export const (Icon\w+) = [^;]*?<Glyph size=\{size\}>(.*?)<\/Glyph>/gs],
]) {
  for (const [, name, inner] of readFileSync(join(web, file), 'utf8').matchAll(pattern)) glyphs.set(kebab(name), attributes(inner));
}
if (glyphs.size === 0) throw new Error('No glyphs were found.');

const folder = join(here, 'InsideEscala', 'Assets.xcassets', 'Glyphs');
rmSync(folder, { recursive: true, force: true });
mkdirSync(folder, { recursive: true });
writeFileSync(join(folder, 'Contents.json'), `${JSON.stringify({ info: { author: 'xcode', version: 1 }, properties: { 'provides-namespace': true } }, null, 2)}\n`);
for (const [name, inner] of glyphs) {
  const set = join(folder, `${name}.imageset`);
  mkdirSync(set);
  writeFileSync(join(set, `${name}.svg`),
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="#000" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${inner}</svg>\n`);
  writeFileSync(join(set, 'Contents.json'), `${JSON.stringify({
    images: [{ filename: `${name}.svg`, idiom: 'universal' }],
    info: { author: 'xcode', version: 1 },
    properties: { 'preserves-vector-representation': true, 'template-rendering-intent': 'template' },
  }, null, 2)}\n`);
}

// The colors: every one the tokens name, with what it stands for followed to its value.
const named = new Map([...readFileSync(join(web, 'design', 'tokens.css'), 'utf8').matchAll(/^\s*--([a-z0-9-]+):\s*([^;]+);/gm)].map(([, name, value]) => [name, value.trim()]));
const valueOf = (name, seen = new Set()) => {
  const value = named.get(name);
  if (!value || seen.has(name)) return null;
  const other = value.match(/^var\(--([a-z0-9-]+)\)$/);
  return other ? valueOf(other[1], seen.add(name)) : /^#[0-9a-f]{6}$/i.test(value) ? value.slice(1).toLowerCase() : null;
};
const camel = (name) => name.replace(/-([a-z0-9])/g, (_, next) => next.toUpperCase());
const colors = [...named.keys()].map((name) => [name, valueOf(name)]).filter(([, hex]) => hex);
if (colors.length === 0) throw new Error('No colors were found.');
writeFileSync(join(here, 'InsideEscala', 'Design', 'Palette.swift'), `// Written by ios/sync-design.mjs from src/web/design/tokens.css. Do not edit.

import SwiftUI

extension Color {
${colors.map(([name, hex]) => `    static let ${camel(name)} = Color(hex: 0x${hex})`).join('\n')}
}
`);

console.log(`${glyphs.size} glyphs and ${colors.length} colors.`);
