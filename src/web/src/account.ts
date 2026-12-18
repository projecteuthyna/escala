// The masthead's one action: Sign in, or once signed in, who you are, with
// the ways out. The server holds the session; this only asks it who is here.

import { el } from './questions';

export interface Me {
  name: string;
  email: string;
  /** Whether this account may see the survey's results. */
  results: boolean;
}

export async function whoIsHere(): Promise<Me | null> {
  try {
    const response = await fetch('/api/me', { headers: { accept: 'application/json' } });
    return response.ok ? ((await response.json()) as Me) : null;
  } catch {
    return null;
  }
}

function showProfile(me: Me): void {
  const name = me.name || me.email || 'Signed in';
  el('profile-short').textContent = name.split(/\s+/)[0] ?? name;
  el('profile-name').textContent = name;
  const email = el('profile-email');
  email.textContent = me.email;
  email.hidden = !me.email || me.email === name;
  el('profile-results').hidden = !me.results;
}

function wireProfile(): void {
  const profile = el<HTMLDetailsElement>('profile');
  const dialog = el<HTMLDialogElement>('delete-dialog');
  const confirm = el<HTMLButtonElement>('delete-confirm');
  const error = el('delete-error');

  // The menu closes on a click outside it, and on Escape.
  document.addEventListener('click', (event) => {
    if (profile.open && !profile.contains(event.target as Node)) profile.open = false;
  });
  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && profile.open && !dialog.open) {
      profile.open = false;
      profile.querySelector('summary')?.focus();
    }
  });

  el('delete-open').addEventListener('click', () => {
    profile.open = false;
    error.hidden = true;
    dialog.showModal();
  });
  el('delete-cancel').addEventListener('click', () => dialog.close());

  confirm.addEventListener('click', async () => {
    confirm.disabled = true;
    error.hidden = true;
    try {
      const response = await fetch('/api/me/delete', { method: 'POST' });
      if (response.status === 204 || response.status === 401) {
        window.location.assign('/');
        return;
      }
      error.hidden = false;
    } catch {
      error.hidden = false;
    }
    confirm.disabled = false;
  });
}

/** Fills in the masthead for whoever is here, and says who that is. */
export async function account(): Promise<Me | null> {
  const me = await whoIsHere();
  if (me) {
    showProfile(me);
    wireProfile();
  }
  el('account').dataset.state = me ? 'signed-in' : 'signed-out';
  return me;
}
