// How a page kept as Markdown, an Association document and the list of rules are read. All of them are made up.
import { expect, test } from 'vitest';
import { isPage, readHowItWorks, readOfficial, readPage, readRules } from './governance';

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

test('only an owner\u2019s part and the three roles have a page', () => {
  expect(isPage('your-part')).toBe(true);
  expect(isPage('board')).toBe(true);
  expect(isPage('treasurer')).toBe(false);
  expect(isPage('../board')).toBe(false);
});

const kept = `<article data-title="Kite &amp; Balloon Policy" data-short="Kites" data-source="source/policies/kites.pdf" data-effective="2024-08-17" data-revision="02">
  <section data-kind="part" id="flying">
    <h3>Flying</h3>
    <p>No kites in the lobby &amp; none in the &ldquo;garage&rdquo;.</p>
    <section data-kind="item" data-num="1" id="flying.1"><p><span class="num">1.</span> A made-up item.</p></section>
  </section>
  <p class="note">A made-up note of ours.</p>
</article>`;

test('an Association document says what it is, and its text is shown in its own form', () => {
  const read = readOfficial(kept, 'A rule');

  expect(read.title).toBe('Kite & Balloon Policy');
  expect(read.meta).toBe('In effect August 17, 2024 · Revision 02');
  expect(read.html).not.toContain('<article');
  expect(read.html).not.toContain('source/policies');
  expect(read.html).toContain('<section id="flying" data-kind="part">');
  expect(read.html).toContain('<p>No kites in the lobby &amp; none in the &ldquo;garage&rdquo;.</p>');
  expect(read.html).toContain('<span class="num">1.</span>');
  expect(read.html).toContain('<p class="note">A made-up note of ours.</p>');
  expect(read.parts).toEqual([]);
});

test('a document with articles lists them, and marks what an amendment changed without saying where it is kept', () => {
  const read = readOfficial(`<article data-title="Made-up Bylaws" data-effective="2020-10-20" data-amended-by="source/x.pdf">
    <section data-kind="article" data-num="1" id="a1"><h2><span class="num">Article 1.</span> Kites &amp; Balloons</h2>
      <section data-kind="provision" data-num="1.1" id="s1.1" data-amended-by="source/x.pdf"><p>Made up.</p></section>
    </section>
    <section data-kind="exhibit" id="xa"><h2>Exhibit A</h2></section></article>`, 'The Bylaws');

  expect(read.meta).toBe('In effect October 20, 2020 · As amended');
  expect(read.parts).toEqual([{ id: 'a1', label: 'Article 1. Kites & Balloons' }, { id: 'xa', label: 'Exhibit A' }]);
  expect(read.html).toContain('<section id="s1.1" data-kind="provision" data-amended>');
  expect(read.html).not.toContain('source/x.pdf');
});

test('anything outside the form is shown as text, and nothing is left open', () => {
  const read = readOfficial('<article><p onclick="alert(1)" style="color:red" class="big" id="a b">One <script>alert(1)</script> <img src=x onerror=alert(1)> <a href="javascript:alert(1)">two</a> & three</p></span><section><p>Open', 'A rule');

  expect(read.title).toBe('A rule');
  expect(read.meta).toBeNull();
  expect(read.html).not.toMatch(/<script|<img|<a |onclick|style=|class=|id=/);
  expect(read.html).toContain('&lt;script&gt;alert(1)&lt;/script&gt;');
  expect(read.html).toContain('&lt;img src=x onerror=alert(1)&gt;');
  expect(read.html).toContain('&amp; three</p>');
  expect(read.html.endsWith('<section><p>Open</p></section>')).toBe(true);
});

test('the list of rules leaves out an entry that is not whole', () => {
  const rules = readRules({ rules: [
    { slug: 'kites', name: 'Kites', title: 'Kite Policy', effective: '2024-08-17', blurb: 'A made-up rule about kites.' },
    { slug: '../bylaws', name: 'Elsewhere', blurb: 'Not a rule.' },
    { slug: 'hoops', name: 'Hoops', blurb: ' ' },
    null,
  ] });

  expect(rules).toEqual([{ slug: 'kites', name: 'Kites', blurb: 'A made-up rule about kites.' }]);
  expect(readRules(null)).toEqual([]);
  expect(readRules({ rules: 'none' })).toEqual([]);
});

test('the overview is its opening and its sections, without the parts that are not whole', () => {
  const overview = readHowItWorks({
    title: 'The club belongs to its members.',
    lead: 'A made-up club.',
    sections: [
      {
        id: 'who', title: 'Who does what', note: 'In order.', href: '/governance/your-part', link: 'Your part',
        briefs: [
          { label: 'Every member', title: 'The club', about: 'All of them.', href: '/governance/association', link: 'The club' },
          { title: 'A law', about: 'Kept elsewhere.', href: 'https://example.com/law', link: 'Read it' },
          { title: 'A trap', about: 'Its link goes nowhere good.', href: 'javascript:alert(1)', link: 'Press' },
          { title: 'Off the site', about: 'So does this one.', href: '//example.com', link: 'Press' },
          { title: 'No words' },
          null,
        ],
      },
      { id: 'empty', title: 'Nothing in it', briefs: [] },
      { title: 'No id', briefs: [{ title: 'A thing', about: 'Something.' }] },
    ],
  });

  expect(overview).toEqual({
    title: 'The club belongs to its members.',
    lead: 'A made-up club.',
    sections: [{
      id: 'who', title: 'Who does what', note: 'In order.', href: '/governance/your-part', link: 'Your part',
      briefs: [
        { label: 'Every member', title: 'The club', about: 'All of them.', href: '/governance/association', link: 'The club' },
        { label: null, title: 'A law', about: 'Kept elsewhere.', href: 'https://example.com/law', link: 'Read it' },
        { label: null, title: 'A trap', about: 'Its link goes nowhere good.', href: null, link: null },
        { label: null, title: 'Off the site', about: 'So does this one.', href: null, link: null },
      ],
    }],
  });
});

test('an overview with no opening is none at all', () => {
  expect(readHowItWorks(null)).toBeNull();
  expect(readHowItWorks({ title: 'Only a title', sections: [] })).toBeNull();
});
