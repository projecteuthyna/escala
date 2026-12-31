// Writes what the app takes from the design system as the site has it in
// src/web/design: the colors and the glyphs, as Kotlin in the app's design
// package, and the brand's pictures and the fonts, as resources. None of it is
// edited by hand. Run it after the site's copy of the design system changes:
//   node android/sync-design.mjs
import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const web = join(here, '..', 'src', 'web');
const ios = join(here, '..', 'ios', 'InsideEscala');
const main = join(here, 'app', 'src', 'main');
const design = join(main, 'kotlin', 'com', 'projecteuthyna', 'escala', 'design');

// The glyphs: the design system's own, and the few the site adds to them.
// Each is a list of strokes on a 24 by 24 grid, every shape as a path.
const kebab = (name) => name.replace(/^Icon/, '').replace(/([a-z0-9])([A-Z])/g, '$1-$2').toLowerCase();
const number = (text, name, fallback) => {
  const found = text.match(new RegExp(`\\b${name}="([^"]*)"`));
  return found ? Number(found[1]) : fallback;
};
const strokes = (inner, name) => [...inner.matchAll(/<(\w+)\b([^>]*?)\/?>/g)].map(([, shape, has]) => {
  if (shape === 'path') return has.match(/\bd="([^"]*)"/)[1].replace(/\s+/g, ' ').trim();
  if (shape === 'circle') {
    const [x, y, r] = [number(has, 'cx'), number(has, 'cy'), number(has, 'r')];
    return `M${x - r} ${y}a${r} ${r} 0 1 0 ${2 * r} 0a${r} ${r} 0 1 0 ${-2 * r} 0z`;
  }
  if (shape === 'rect') {
    const [x, y, w, h] = [number(has, 'x', 0), number(has, 'y', 0), number(has, 'width'), number(has, 'height')];
    const r = number(has, 'rx', number(has, 'ry', 0));
    if (!r) return `M${x} ${y}h${w}v${h}h${-w}z`;
    return `M${x + r} ${y}h${w - 2 * r}a${r} ${r} 0 0 1 ${r} ${r}v${h - 2 * r}a${r} ${r} 0 0 1 ${-r} ${r}h${-(w - 2 * r)}a${r} ${r} 0 0 1 ${-r} ${-r}v${-(h - 2 * r)}a${r} ${r} 0 0 1 ${r} ${-r}z`;
  }
  throw new Error(`The glyph ${name} has a <${shape}>, which this doesn't know how to draw.`);
});
const glyphs = new Map();
for (const [file, pattern] of [
  ['design/components/Icons.jsx', /export function (Icon\w+)\(p\) \{ return <Glyph \{\.\.\.p\}>(.*?)<\/Glyph>; \}/gs],
  ['src/site/Icons.tsx', /export const (Icon\w+) = [^;]*?<Glyph size=\{size\}>(.*?)<\/Glyph>/gs],
]) {
  for (const [, name, inner] of readFileSync(join(web, file), 'utf8').matchAll(pattern)) glyphs.set(kebab(name), strokes(inner, name));
}
if (glyphs.size === 0) throw new Error('No glyphs were found.');

// The brand's drawings that are one flat shape: the word mark and the palmettes.
const drawing = (file) => {
  const svg = readFileSync(file, 'utf8');
  const [, , , width, height] = svg.match(/viewBox="(\S+) (\S+) (\S+) (\S+)"/);
  // A path may be moved and turned: translate(x y) and then rotate(degrees), which is all these drawings use.
  const paths = [...svg.matchAll(/<path\b([^>]*?)\bd="([^"]*)"/g)].map(([, has, d]) => {
    const moved = has.match(/translate\(([-\d.]+)[ ,]+([-\d.]+)\)/);
    const turned = has.match(/rotate\(([-\d.]+)\)/);
    if (/transform=/.test(has) && !moved && !turned) throw new Error(`${file} has a transform this doesn't know.`);
    return { d, x: moved ? Number(moved[1]) : 0, y: moved ? Number(moved[2]) : 0, turn: turned ? Number(turned[1]) : 0, evenOdd: /fill-rule="evenodd"/.test(has) };
  });
  return { width: Number(width), height: Number(height), paths };
};
const drawings = {
  wordmark: drawing(join(web, 'design', 'brand', 'wordmark-small-reverse.svg')),
  palmettes: drawing(join(ios, 'Assets.xcassets', 'palmettes.imageset', 'palmettes.svg')),
};

const quoted = (text) => `"${text}"`;
writeFileSync(join(design, 'GlyphData.kt'), `// Written by android/sync-design.mjs from src/web/design. Do not edit.

package com.projecteuthyna.escala.design

/** The strokes of each glyph, on a 24 by 24 grid. */
internal val glyphStrokes: Map<String, List<String>> = mapOf(
${[...glyphs].map(([name, paths]) => `    ${quoted(name)} to listOf(${paths.map(quoted).join(', ')}),`).join('\n')}
)

/** A shape in a drawing: its outline, where it is moved to and how far it is turned there. */
internal class Shape(val d: String, val x: Float = 0f, val y: Float = 0f, val turn: Float = 0f, val evenOdd: Boolean = false)

/** A drawing of the brand's in one flat ink. */
internal class Drawn(val width: Float, val height: Float, val paths: List<Shape>)

internal val drawings: Map<String, Drawn> = mapOf(
${Object.entries(drawings).map(([name, { width, height, paths }]) => `    ${quoted(name)} to Drawn(${width}f, ${height}f, listOf(\n${paths.map(({ d, x, y, turn, evenOdd }) => `        Shape(${quoted(d)}, ${x}f, ${y}f, ${turn}f, ${evenOdd}),`).join('\n')}\n    )),`).join('\n')}
)
`);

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
writeFileSync(join(design, 'Palette.kt'), `// Written by android/sync-design.mjs from src/web/design/tokens.css. Do not edit.

package com.projecteuthyna.escala.design

import androidx.compose.ui.graphics.Color

object Palette {
${colors.map(([name, hex]) => `    val ${camel(name)} = Color(0xFF${hex})`).join('\n')}
}
`);

// The brand's pictures and the fonts, under the names a resource may have.
const copies = [
  [join(web, 'design', 'brand', 'mark-cobalt.png'), 'drawable-nodpi/mark_cobalt.png'],
  [join(web, 'design', 'brand', 'ornament-top-ink.png'), 'drawable-nodpi/ornament_top_ink.png'],
  [join(web, 'design', 'brand', 'ornament-bottom-ink.png'), 'drawable-nodpi/ornament_bottom_ink.png'],
  ...['Garamond-Regular', 'Garamond-Medium', 'Garamond-Italic', 'Jost-Regular', 'Jost-Medium', 'Jost-SemiBold', 'Forum-Regular'].map((font) =>
    [join(ios, 'Resources', 'Fonts', `Escala${font}.ttf`), `font/escala_${font.toLowerCase().replace('-', '_')}.ttf`]),
];
for (const [from, to] of copies) {
  mkdirSync(dirname(join(main, 'res', to)), { recursive: true });
  copyFileSync(from, join(main, 'res', to));
}

// The icons the phone itself draws, which can't be the app's own code: the launcher's, and the one a notification carries.
const { width, height, paths } = drawings.palmettes;
const vector = (side, across, ink) => {
  const scale = across / width;
  return `<?xml version="1.0" encoding="utf-8"?>
<!-- Written by android/sync-design.mjs. Do not edit. -->
<vector xmlns:android="http://schemas.android.com/apk/res/android" android:width="${side}dp" android:height="${side}dp" android:viewportWidth="${side}" android:viewportHeight="${side}">
    <group android:scaleX="${scale.toFixed(5)}" android:scaleY="${scale.toFixed(5)}" android:translateX="${((side - across) / 2).toFixed(3)}" android:translateY="${((side - height * scale) / 2).toFixed(3)}">
${paths.map(({ d, x, y, turn, evenOdd }) => `        <group android:translateX="${x}" android:translateY="${y}" android:rotation="${turn}"><path android:fillColor="${ink}"${evenOdd ? ' android:fillType="evenOdd"' : ''} android:pathData="${d}" /></group>`).join('\n')}
    </group>
</vector>
`;
};
mkdirSync(join(main, 'res', 'drawable'), { recursive: true });
writeFileSync(join(main, 'res', 'drawable', 'ic_launcher_foreground.xml'), vector(108, 56, '#fdfdfb'));
writeFileSync(join(main, 'res', 'drawable', 'ic_notice.xml'), vector(24, 22, '#ffffff'));
writeFileSync(join(main, 'res', 'values', 'colors.xml'), `<?xml version="1.0" encoding="utf-8"?>
<!-- Written by android/sync-design.mjs. Do not edit. -->
<resources>
    <color name="cobalt">#${valueOf('cobalt-900')}</color>
</resources>
`);

console.log(`${glyphs.size} glyphs, ${colors.length} colors, ${Object.keys(drawings).length} drawings and ${copies.length} files.`);
