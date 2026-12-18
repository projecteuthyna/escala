// The home page: the way in to the survey, or, for someone who has taken it,
// the suggestion box.

import { account } from './account';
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
  const note = el<HTMLTextAreaElement>('note');
  const send = el<HTMLButtonElement>('note-send');
  const said = el('note-said');
  const say = (text: string, failed: boolean): void => {
    said.textContent = text;
    said.classList.toggle('box-said--failed', failed);
    said.hidden = false;
  };

  note.addEventListener('input', () => {
    send.disabled = note.value.trim() === '';
    said.hidden = true;
  });
  el<HTMLFormElement>('note-form').addEventListener('submit', async (event) => {
    event.preventDefault();
    if (note.value.trim() === '') return;
    send.disabled = true;
    try {
      const response = await fetch('/api/notes', {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ note: note.value }),
      });
      if (response.ok) {
        note.value = '';
        say('Your note is in.', false);
        return;
      }
      say(response.status === 429 ? 'The box has had a lot from here today. Try again tomorrow.' : 'Your note didn’t go through. Try again in a moment.', true);
    } catch {
      say('Your note didn’t go through. Try again in a moment.', true);
    }
    send.disabled = false;
  });
}

const [, taken] = await Promise.all([account(), surveyTaken()]);
if (taken) wireSuggestionBox();
el('welcome').dataset.survey = taken ? 'taken' : 'open';
