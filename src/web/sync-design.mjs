// Writes src/web/design from the Escala design system, which is kept in a
// private artifact. Only what the pages need to be served comes across: the
// tokens, the styles, the components, the fonts and the marks. The design
// system's documentation stays where it is.
//
//   node sync-design.mjs <folder>
//
// <folder> holds the artifact's files as saved to disk: its `project` folder
// (tokens.json, design-system.json, components, fonts) and beside it the
// marks, each saved under its asset id, as design-system.json lists them.
//
// Everything in src/web/design is written by this script. To change it,
// change the artifact and run this again; to use another component or
// another mark, add its name below.
import { cpSync, existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, extname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

/** The components that come across: each one's styles, imported in src/app/styles.css, and its source, imported from design/components. */
const COMPONENTS = ['Button', 'Ornament', 'Document', 'Composer', 'Options', 'Contents', 'Brief', 'Choices', 'Ask', 'Field', 'Switch', 'Facts', 'Tabs', 'Person',
  'Avatar', 'Badge', 'IconButton', 'Search', 'Chip', 'Row', 'Menu', 'Thread', 'Scrollwork', 'Split', 'Shell', 'Band', 'Page', 'Opening', 'Sheet', 'Door', 'Pills', 'Carousel', 'DateCard'];
/** What the components share among themselves. */
const SHARED = ['DSLink.jsx', 'Icons.jsx', 'devWarn.js'];
/** The marks the pages show, by name in the artifact's Brand group. */
const MARKS = ['wordmark-small-ink.svg', 'wordmark-small-reverse.svg', 'ornament-top-ink.png', 'ornament-bottom-ink.png', 'mark-cobalt.png'];
/** Where the app serves the fonts from. */
const FONT_BASE = '/assets/fonts/';

const given = process.argv[2];
if (!given) {
  console.error('Give the folder the artifact\'s files were saved to.');
  process.exit(1);
}
const source = resolve(given);
const project = join(source, 'project');
const out = join(dirname(fileURLToPath(import.meta.url)), 'design');
const read = (path) => readFileSync(join(project, path), 'utf8');

const tokens = JSON.parse(read('tokens.json'));
const system = JSON.parse(read('design-system.json'));

// One custom property per token. A colour's value is a string, or an object
// keyed by theme; the first theme goes on :root and each other one under
// [data-theme]. A page names its theme, so nothing follows the device.
const alias = (value) => String(value).replace(/\{([a-zA-Z0-9-]+)\}/g, 'var(--$1)');
const groups = ['color', 'spacing', 'radius', 'shadow', 'fontSize', 'fontWeight', 'lineHeight', 'letterSpacing', 'borderWidth', 'size'];
const themes = (tokens.color.themes || [{ id: 'light' }]).map((theme) => theme.id);
const first = themes[0];
const valueFor = (value, theme) => (value && typeof value === 'object' ? value[theme] ?? value[first] : value);

let css = '/* Written by sync-design.mjs from the design system\'s tokens. Do not edit. */\n';
for (const font of tokens.type.fonts) {
  const file = font.file.replace(/^fonts\//, '');
  css += `@font-face { font-family: "${font.family}"; src: url("${FONT_BASE}${file}") format("woff2"); font-weight: ${font.weight}; font-style: ${font.style || 'normal'}; font-display: swap; }\n`;
}
css += ':root {\n';
for (const [name, value] of Object.entries(tokens.type.families)) css += `  --font-${name}: ${value};\n`;
for (const group of groups) {
  for (const token of tokens[group]?.tokens || []) css += `  --${token.name}: ${alias(valueFor(token.value, first))};\n`;
}
css += '}\n';
for (const theme of themes.slice(1)) {
  let body = '';
  for (const group of groups) {
    for (const token of tokens[group]?.tokens || []) {
      const value = token.value;
      if (value && typeof value === 'object' && value[theme] != null && value[theme] !== value[first]) {
        body += `  --${token.name}: ${alias(value[theme])};\n`;
      }
    }
  }
  if (body) css += `:root[data-theme="${theme}"] {\n${theme === 'dark' ? '  color-scheme: dark;\n' : ''}${body}}\n`;
}

rmSync(out, { recursive: true, force: true });
mkdirSync(join(out, 'fonts'), { recursive: true });
mkdirSync(join(out, 'brand'), { recursive: true });

writeFileSync(join(out, 'tokens.css'), css);
cpSync(join(project, 'components/roles.css'), join(out, 'roles.css'));
cpSync(join(project, 'components/base.css'), join(out, 'base.css'));
for (const name of COMPONENTS) {
  cpSync(join(project, 'components', name, `${name}.css`), join(out, `${name.toLowerCase()}.css`));
}

// The components' sources, with what they share and the types that describe them.
// index.js names the ones that came across, in the artifact's order.
mkdirSync(join(out, 'components'));
const exported = (line) => /^export \{ [\w, ]+ \} from '\.\/(\w+)\.jsx';$/.exec(line)?.[1];
const index = read('components/index.js').split('\n')
  .filter((line) => !line.startsWith('//') && (!exported(line) || COMPONENTS.includes(exported(line)) || SHARED.includes(`${exported(line)}.jsx`)));
writeFileSync(join(out, 'components/index.js'), `// Written by sync-design.mjs from the design system's components. Do not edit.\n${index.join('\n')}`);
for (const file of [...COMPONENTS.map((name) => `${name}.jsx`), ...SHARED, 'index.d.ts']) {
  cpSync(join(project, 'components', file), join(out, 'components', file));
}

// The fonts the tokens name, and each licence that travels with them.
for (const font of tokens.type.fonts) cpSync(join(project, font.file), join(out, 'fonts', font.file.replace(/^fonts\//, '')));
for (const file of readdirSync(join(project, 'fonts'))) {
  if (extname(file) === '.txt') cpSync(join(project, 'fonts', file), join(out, 'fonts', file));
}

// A mark is an asset of the artifact, saved under its id.
const brand = system.assetGroups?.Brand?.files || {};
for (const name of MARKS) {
  const entry = brand[name];
  if (!entry) throw new Error(`The design system has no mark called ${name}.`);
  const saved = join(source, `${entry.blob}${extname(name)}`);
  if (!existsSync(saved)) throw new Error(`${name} isn't in ${source}: save the asset ${entry.blob} there first.`);
  cpSync(saved, join(out, 'brand', name));
}

console.log(`Wrote ${out}: ${themes.length} theme(s), ${COMPONENTS.length} component(s), ${tokens.type.fonts.length} font file(s), ${MARKS.length} mark(s).`);
