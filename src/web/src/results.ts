// The survey's results, for the accounts allowed to see them: the counts,
// what was written, and where it came from, with a way to block a source
// that misuses the survey and to remove what it sent.

import { account } from './account';
import { OTHER, USES, el, labelOf } from './questions';

interface Tally { key: string; count: number }
interface Answers {
  id: string; receivedOn: string; wants: string; uses: string[]; usesOther: string;
  mattersMost: string; inTheWay: string; anythingElse: string;
}
interface Note { id: string; receivedOn: string; note: string }
interface Source { source: string; firstAt: string; lastAt: string; surveys: number; notes: number; refused: number; blocked: boolean }
interface Results {
  responses: number; accounts: number; uses: Tally[]; mattersMost: Tally[];
  answers: Answers[]; notes: Note[]; sources: Source[];
}

type Child = Node | string | null | false;
function make<K extends keyof HTMLElementTagNameMap>(tag: K, className: string, ...children: Child[]): HTMLElementTagNameMap[K] {
  const node = document.createElement(tag);
  if (className) node.className = className;
  node.append(...children.filter((c): c is Node | string => c !== null && c !== false));
  return node;
}

const day = (date: string): string =>
  new Date(`${date}T12:00:00`).toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
const moment = (at: string): string =>
  new Date(at).toLocaleString('en-US', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
const count = (n: number, one: string, many: string): string => `${n} ${n === 1 ? one : many}`;

function button(label: string, kind: string, act: () => Promise<void>): HTMLButtonElement {
  const b = make('button', `es-btn es-btn--${kind} es-btn--md`, label);
  b.type = 'button';
  b.addEventListener('click', async () => {
    b.disabled = true;
    await act();
    b.disabled = false;
  });
  return b;
}

async function post(path: string): Promise<void> {
  const response = await fetch(`/api/results/${path}`, { method: 'POST' });
  if (!response.ok) throw new Error(`${path} answered ${response.status}`);
  await draw();
}

function tally(list: HTMLElement, tallies: Tally[], of: number, every: string[]): void {
  const counts = new Map(tallies.map((t) => [t.key, t.count]));
  const keys = [...new Set([...tallies.map((t) => t.key), ...every])];
  list.replaceChildren(...keys.map((key) => {
    const n = counts.get(key) ?? 0;
    const bar = make('span', 'tally-bar');
    bar.style.width = `${of > 0 ? Math.round((n / of) * 100) : 0}%`;
    return make('li', '', make('span', 'tally-label', labelOf(key)), make('span', 'es-value tally-count', String(n)), bar);
  }));
  if (keys.length === 0) list.replaceChildren(make('li', 'results-none', 'Nothing yet.'));
}

function said(list: HTMLElement, items: HTMLElement[]): void {
  list.replaceChildren(...(items.length > 0 ? items : [make('li', 'results-none', 'Nothing yet.')]));
}

function line(label: string, text: string): HTMLElement | null {
  return text ? make('p', 'said-line', make('span', 'said-label', label), text) : null;
}

function whole(a: Answers): HTMLElement {
  const chose = [...a.uses.map(labelOf), ...(a.usesOther ? [`Something else: ${a.usesOther}`] : [])];
  const most = a.mattersMost === OTHER ? a.usesOther : a.mattersMost ? labelOf(a.mattersMost) : '';
  return make('li', '',
    make('p', 'es-value--small', day(a.receivedOn)),
    line('Wants', a.wants), line('Would use', chose.join(' · ')), line('Matters most', most),
    line('In the way', a.inTheWay), line('Anything else', a.anythingElse),
    button('Remove', 'quiet', async () => {
      if (window.confirm('Remove this response for good?')) await post(`answers/${a.id}/remove`);
    }));
}

function sources(table: HTMLTableElement, rows: Source[]): void {
  const head = make('tr', '', ...['Source', 'First', 'Last', 'Surveys', 'Notes', 'Refused', ''].map((h) => make('th', '', h)));
  table.replaceChildren(make('thead', '', head), make('tbody', '', ...rows.map((s) => make('tr', s.blocked ? 'is-blocked' : '',
    make('td', 'es-value', s.source.slice(0, 8)),
    make('td', '', moment(s.firstAt)), make('td', '', moment(s.lastAt)),
    make('td', 'es-value', String(s.surveys)), make('td', 'es-value', String(s.notes)), make('td', 'es-value', String(s.refused)),
    make('td', '', s.blocked
      ? button('Unblock', 'secondary', () => post(`sources/${s.source}/unblock`))
      : button('Block', 'danger', () => post(`sources/${s.source}/block`)))))));
  if (rows.length === 0) table.replaceChildren(make('caption', 'results-none', 'Nothing has been sent yet.'));
}

async function draw(): Promise<void> {
  const response = await fetch('/api/results', { headers: { accept: 'application/json' } });
  if (!response.ok) {
    el('results-summary').textContent = 'The results can’t be read right now.';
    return;
  }
  const r = (await response.json()) as Results;
  el('results-summary').textContent =
    `${count(r.responses, 'response', 'responses')}, ${count(r.notes.length, 'note', 'notes')} in the suggestion box, and `
    + `${count(r.accounts, 'account', 'accounts')} whose owner has taken the survey.`;
  tally(el('uses'), r.uses, r.responses, USES.map(([key]) => key));
  tally(el('most'), r.mattersMost, r.responses, []);
  said(el('wants'), r.answers.filter((a) => a.wants).map((a) => make('li', '', make('p', 'said-line', a.wants))));
  said(el('answers'), r.answers.map(whole));
  said(el('notes'), r.notes.map((n) => make('li', '',
    make('p', 'es-value--small', day(n.receivedOn)), make('p', 'said-line', n.note),
    button('Remove', 'quiet', async () => {
      if (window.confirm('Remove this note for good?')) await post(`notes/${n.id}/remove`);
    }))));
  sources(el<HTMLTableElement>('sources'), r.sources);
}

await account();
await draw();
