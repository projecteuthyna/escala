// The home page: the way in to the survey, or, for someone who has taken it,
// the suggestion box.

import { account } from './account';
import { composer } from './composer';
import { el } from './questions';

async function surveyTaken(): Promise<boolean> {
  try {
    const response = await fetch('/api/survey', { headers: { accept: 'application/json' } });
    return response.ok && ((await response.json()) as { taken: boolean }).taken;
  } catch {
    return false;
  }
}

function wireSuggestionBox(): void {
  const form = el<HTMLFormElement>('note-form');
  const { area: note, refresh } = composer(form);
  const send = el<HTMLButtonElement>('note-send');
  const key = el('note-key');
  const failed = el('note-failed');
  key.textContent = `${/Mac|iPhone|iPad/.test(navigator.platform) ? '⌘' : 'Ctrl'} Enter`;

  let sending = false;
  const settle = (): void => {
    const empty = note.value.trim() === '';
    send.disabled = empty || sending;
    key.hidden = empty;
  };
  note.addEventListener('input', () => {
    failed.hidden = true;
    settle();
  });
  note.addEventListener('keydown', (event) => {
    if (event.key === 'Enter' && (event.metaKey || event.ctrlKey)) {
      event.preventDefault();
      form.requestSubmit();
    }
  });

  /** A note that went in joins the list under the box: the proof that it landed. */
  function showSent(text: string): void {
    const item = document.createElement('li');
    const when = document.createElement('p');
    when.className = 'es-value--small sent-when';
    when.textContent = new Date().toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
    const body = document.createElement('p');
    body.className = 'sent-text';
    body.textContent = text;
    item.append(when, body);
    el('sent-list').prepend(item);
    el('sent').hidden = false;
    el('sent-status').textContent = 'Your note is in.';
  }

  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    const text = note.value.trim();
    if (text === '' || sending) return;
    sending = true;
    settle();
    let problem = 'Your note didn’t go through. Try again in a moment.';
    try {
      const response = await fetch('/api/notes', {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ note: note.value }),
      });
      if (response.ok) {
        problem = '';
        note.value = '';
        refresh();
        showSent(text);
        note.focus();
      } else if (response.status === 429) {
        problem = 'The box has had a lot from here today. Try again tomorrow.';
      }
    } catch {
      // The note stays in the box, to send again.
    }
    failed.textContent = problem;
    failed.hidden = problem === '';
    sending = false;
    settle();
  });
}

const [, taken] = await Promise.all([account(), surveyTaken()]);
if (taken) wireSuggestionBox();
el('welcome').dataset.survey = taken ? 'taken' : 'open';
