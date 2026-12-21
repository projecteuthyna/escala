// Puts the fonts and marks the pages use where the site serves them from:
// src/web/design, written from the design system, into public/assets. The
// stylesheet names the fonts by that address.
import { cp, mkdir, rm } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const web = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const out = resolve(web, 'public/assets');

await rm(out, { recursive: true, force: true });
await mkdir(out, { recursive: true });
await cp(resolve(web, 'design/fonts'), resolve(out, 'fonts'), { recursive: true });
await cp(resolve(web, 'design/brand'), resolve(out, 'brand'), { recursive: true });
