// The composer: one raised sheet to write in. This wires what the sheet does
// around its textarea: it grows with the text, takes a click anywhere on it,
// and counts down near the end of what it holds.

const growsAlone = typeof CSS !== 'undefined' && CSS.supports('field-sizing', 'content');

export interface Composer {
  area: HTMLTextAreaElement;
  /** Settles the sheet after its text is set from script. */
  refresh(): void;
}

export function composer(sheet: HTMLElement): Composer {
  const area = sheet.querySelector('textarea');
  if (!area) throw new Error('A composer has no textarea');
  const count = sheet.querySelector<HTMLElement>('.es-composer__count');

  function refresh(): void {
    if (!growsAlone) {
      area!.style.height = 'auto';
      area!.style.height = `${area!.scrollHeight}px`;
    }
    if (count && area!.maxLength > 0) {
      const left = area!.maxLength - area!.value.length;
      count.hidden = left > area!.maxLength / 10;
      count.textContent = `${left} left`;
      count.classList.toggle('es-composer__count--near', left <= 50);
    }
  }

  area.addEventListener('input', refresh);
  // The whole sheet is the target, not only the lines already written.
  sheet.addEventListener('pointerdown', (event) => {
    if (event.target === area || (event.target as HTMLElement).closest('button')) return;
    event.preventDefault();
    area.focus();
  });
  refresh();
  return { area, refresh };
}
