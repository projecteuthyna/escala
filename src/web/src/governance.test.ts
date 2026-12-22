// How a page kept as Markdown is read. The pages are made up.
import { expect, test } from 'vitest';
import { isRole, readPage } from './governance';

test('the first heading is the title, and the rest is the body', () => {
  const page = readPage('# The Committee\n\nA made-up committee.\n\n## What it does\n\n- **Meets.** Once a year.\n', 'Fallback');

  expect(page.title).toBe('The Committee');
  expect(page.html).not.toContain('<h1>');
  expect(page.html).toContain('<p>A made-up committee.</p>');
  expect(page.html).toContain('<h2>What it does</h2>');
  expect(page.html).toContain('<li><strong>Meets.</strong> Once a year.</li>');
});

test('a page with no title takes the name it was asked for by', () => {
  const page = readPage('It starts with a paragraph.\n', 'The Committee');

  expect(page.title).toBe('The Committee');
  expect(page.html).toContain('<p>It starts with a paragraph.</p>');
});

test('HTML written into a page is shown as text', () => {
  const page = readPage('# A page\n\nBefore <script>alert(1)</script> after.\n\n<img src=x onerror=alert(1)>\n\n[a link](javascript:alert(1))\n', 'A page');

  expect(page.html).not.toContain('<script');
  expect(page.html).not.toContain('<img');
  expect(page.html).not.toContain('href="javascript');
  expect(page.html).toContain('&lt;script&gt;');
});

test('only the three roles have a page', () => {
  expect(isRole('board')).toBe(true);
  expect(isRole('treasurer')).toBe(false);
  expect(isRole('../board')).toBe(false);
});
