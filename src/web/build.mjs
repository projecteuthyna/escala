// Builds the site's pages into the service's wwwroot (or the folder given
// with --out): the pages, a script for each, one stylesheet, and the fonts and
// marks the pages use from src/web/design.
import { build } from 'esbuild';
import { cp, mkdir, readFile, rm, writeFile } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const given = process.argv.indexOf('--out');
const out = resolve(given > 0 ? process.argv[given + 1] : resolve(here, '../Escala/wwwroot'));

await rm(out, { recursive: true, force: true });
await mkdir(resolve(out, 'assets'), { recursive: true });
await build({
  entryPoints: {
    site: resolve(here, 'src/main.ts'), survey: resolve(here, 'src/survey.ts'), results: resolve(here, 'src/results.ts'),
    'site-styles': resolve(here, 'src/styles.css'),
  },
  outdir: resolve(out, 'assets'),
  bundle: true,
  minify: true,
  format: 'esm',
  target: 'es2022',
  // The fonts are served as files, not bundled: the stylesheet names them by address.
  external: ['/assets/*'],
  legalComments: 'linked',
  logLevel: 'info',
});
await cp(resolve(here, 'design/fonts'), resolve(out, 'assets/fonts'), { recursive: true });
await cp(resolve(here, 'design/brand'), resolve(out, 'assets/brand'), { recursive: true });

// A page names the parts it shares with the others, and each is set in here.
for (const page of ['index.html', 'survey.html', 'results.html']) {
  let html = await readFile(resolve(here, page), 'utf8');
  for (const [mark, name] of html.matchAll(/<!-- part: ([a-z-]+) -->/g)) {
    html = html.replace(mark, (await readFile(resolve(here, 'parts', `${name}.html`), 'utf8')).trimEnd());
  }
  await writeFile(resolve(out, page), html);
}
