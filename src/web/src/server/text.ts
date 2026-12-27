// The words of the pages about the site itself, as they are kept in text/.
import 'server-only';
import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import type { OurSlug } from '../ours';

export const readText = (slug: OurSlug): Promise<string> => readFile(join(process.cwd(), 'text', `${slug}.md`), 'utf8');
