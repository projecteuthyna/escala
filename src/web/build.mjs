// Builds the site's pages into the service's wwwroot (or the folder given
// with --out): one page, one script, one stylesheet.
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
  entryPoints: { site: resolve(here, 'src/main.ts'), 'site-styles': resolve(here, 'src/styles.css') },
  outdir: resolve(out, 'assets'),
  bundle: true,
  minify: true,
  format: 'esm',
  target: 'es2022',
  legalComments: 'linked',
  logLevel: 'info',
});
await cp(resolve(here, 'index.html'), resolve(out, 'index.html'));
