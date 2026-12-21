// The survey: an opening, four questions a step at a time, and a thank-you.
// No question is required. The answers are sent once, at Finish.

import { whoIsHere } from './account';
import { composer } from './composer';
import { NONE, OTHER, USES, WRITTEN, el, labelOf } from './questions';

const survey = el('survey');
const wants = el<HTMLTextAreaElement>('wants');
const uses = el('uses');
const other = el<HTMLInputElement>('uses-other');
const otherSheet = el('uses-other-sheet');
const none = el<HTMLInputElement>('uses-none');
const most = el('most');
const inTheWay = el<HTMLTextAreaElement>('in-the-way');
const anythingElse = el<HTMLTextAreaElement>('anything-else');
const sendError = el('send-error');

for (const sheet of survey.querySelectorAll<HTMLElement>('.es-composer')) composer(sheet);

const CHECK = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 6 9 17l-5-5"/></svg>';

/** One option on the sheet. Its checkbox or radio is real but not drawn: the tint and the check show the pick. */
function option(type: 'checkbox' | 'radio', name: string, value: string, label: string): HTMLLabelElement {
  const row = document.createElement('label');
  row.className = 'es-options__option';
  const input = document.createElement('input');
  Object.assign(input, { type, name, value });
  const words = document.createElement('span');
  words.textContent = label;
  row.append(input, words);
  row.insertAdjacentHTML('beforeend', CHECK);
  return row;
}

// The list of what an app might do goes in ahead of "None of these".
uses.prepend(...USES.map(([key, label]) => option('checkbox', 'uses', key, label)));
const picks = (): HTMLInputElement[] => [...uses.querySelectorAll<HTMLInputElement>('input[name="uses"]')];
const picked = (): string[] => picks().filter((p) => p.checked).map((p) => p.value);
const otherText = (): string => other.value.trim();
const markOther = (): void => {
  otherSheet.classList.toggle('es-options__writein--picked', otherText() !== '');
};

// "None of these" stands alone: choosing it clears the rest, and choosing anything else clears it.
uses.addEventListener('change', (event) => {
  if (event.target === none) {
    if (none.checked) {
      for (const pick of picks()) pick.checked = false;
      other.value = '';
      markOther();
    }
  } else if ((event.target as HTMLInputElement).checked) {
    none.checked = false;
  }
});
// "Something else" is a sheet to write on, and writing on it is choosing it, along with any of the others.
other.addEventListener('input', () => {
  if (otherText()) none.checked = false;
  markOther();
});

/** What "Which one matters most?" can offer: what was chosen, and what was written. */
function mostOptions(): Array<[key: string, label: string]> {
  const options: Array<[string, string]> = picked().map((key) => [key, labelOf(key)]);
  if (otherText()) options.push([OTHER, otherText()]);
  if (options.length > 0 && wants.value.trim()) options.push([WRITTEN, labelOf(WRITTEN)]);
  return options;
}

let mattersMost = '';
most.addEventListener('change', (event) => {
  mattersMost = (event.target as HTMLInputElement).value;
});

function drawMost(): void {
  const options = mostOptions();
  if (!options.some(([key]) => key === mattersMost)) mattersMost = '';
  most.replaceChildren(...options.map(([key, label]) => {
    const row = option('radio', 'most', key, label);
    row.querySelector('input')!.checked = key === mattersMost;
    return row;
  }));
}

const QUESTIONS = ['wants', 'uses', 'most', 'else'];

/** The steps this person will see: the third question is skipped when there is nothing to choose between. */
function steps(): string[] {
  return ['intro', 'wants', 'uses', ...(mostOptions().length > 0 ? ['most'] : []), 'else', 'close'];
}

let at = 'intro';
function show(step: string): void {
  at = step;
  if (step === 'most') drawMost();
  // A question keeps its number whatever was answered before it.
  const number = QUESTIONS.indexOf(step) + 1;
  for (const section of survey.querySelectorAll<HTMLElement>('[data-step]')) {
    section.hidden = section.dataset.step !== step;
    const progress = section.querySelector('[data-progress]');
    if (progress && !section.hidden) progress.textContent = `Question ${number} of ${QUESTIONS.length}`;
  }
  el('bar').hidden = number === 0;
  el('bar-fill').style.width = `${Math.round((number / QUESTIONS.length) * 100)}%`;
  window.scrollTo(0, 0);
  // The new step's heading takes the focus, so a screen reader starts there.
  const heading = survey.querySelector<HTMLElement>(`[data-step="${step}"] h1`);
  if (heading) {
    heading.tabIndex = -1;
    heading.focus({ preventScroll: true });
  }
}

async function send(): Promise<boolean> {
  const noneChosen = none.checked;
  if (mostOptions().every(([key]) => key !== mattersMost)) mattersMost = '';
  const answers = {
    wants: wants.value,
    uses: noneChosen ? [NONE] : picked(),
    usesOther: noneChosen ? '' : otherText(),
    mattersMost,
    inTheWay: mattersMost ? inTheWay.value : '',
    anythingElse: anythingElse.value,
  };
  sendError.hidden = true;
  try {
    const response = await fetch('/api/survey', {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify(answers),
    });
    if (response.ok) return true;
    sendError.textContent = response.status === 429
      ? 'We’ve had a lot of surveys from here today. Try again tomorrow.'
      : 'Your answers didn’t go through. Try again in a moment.';
  } catch {
    sendError.textContent = 'Your answers didn’t go through. Try again in a moment.';
  }
  sendError.hidden = false;
  return false;
}

survey.addEventListener('click', async (event) => {
  const button = (event.target as HTMLElement).closest<HTMLButtonElement>('button[data-go]');
  if (!button) return;
  const order = steps();
  const next = order[order.indexOf(at) + (button.dataset.go === 'back' ? -1 : 1)];
  if (!next) return;
  if (next === 'close') {
    button.disabled = true;
    const sent = await send();
    button.disabled = false;
    if (!sent) return;
  }
  show(next);
});

// Someone already signed in isn't asked to create an account.
void whoIsHere().then((me) => {
  el('close-invite').hidden = me !== null;
  el('close-invite-text').hidden = me !== null;
  el('close-signed-in').hidden = me === null;
});
