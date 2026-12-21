// Builds the site's pages into the service's wwwroot (or the folder given
// with --out): the pages, a script for each, one stylesheet, and the fonts and
// marks the pages use from src/web/design.
import { build } from 'esbuild';
import { cp, mkdir, rm } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const given = process.argv.indexOf('--out');
const out = resolve(given > 0 ? process.argv[given + 1] : resolve(here, '../Escala/wwwroot'));

await rm(out, { recursive: true, force: true });
await mkdir(resolve(out, 'assets'), { recursive: true });
await build({
  entryPoints: {
    site: resolve(here, 'src/home.tsx'), survey: resolve(here, 'src/survey.tsx'), results: resolve(here, 'src/results.tsx'),
    'site-styles': resolve(here, 'src/styles.css'),
  },
  outdir: resolve(out, 'assets'),
  bundle: true,
  minify: true,
  format: 'esm',
  // The pages share React and the site's own parts as chunks beside their scripts.
  splitting: true,
  chunkNames: 'chunk-[hash]',
  jsx: 'automatic',
  define: { 'process.env.NODE_ENV': '"production"' },
  target: 'es2022',
  // The fonts are served as files, not bundled: the stylesheet names them by address.
  external: ['/assets/*'],
  legalComments: 'linked',
  logLevel: 'info',
});
await cp(resolve(here, 'design/fonts'), resolve(out, 'assets/fonts'), { recursive: true });
await cp(resolve(here, 'design/brand'), resolve(out, 'assets/brand'), { recursive: true });

// Each page is a shell: React draws it in the browser.
for (const page of ['index.html', 'survey.html', 'results.html']) await cp(resolve(here, page), resolve(out, page));
