import * as React from 'react';
import { IconChevronLeft, IconChevronRight } from './Icons.jsx';

// A short row of cards that runs off its edge, the next one peeking in. A
// round arrow shows on a side while a card is hidden that way. The row starts
// where the card that is open can be seen.
export function Carousel({
  label = undefined,       // the row's accessible name
  previousLabel = 'Previous',
  nextLabel = 'Next',
  className = '',
  children,                // cards, each of one size
  ...rest
}) {
  const row = React.useRef(null);
  const [more, setMore] = React.useState({ before: false, after: false });

  const look = React.useCallback(() => {
    const el = row.current;
    if (!el) return;
    const box = el.getBoundingClientRect();
    const before = !!el.firstElementChild && el.firstElementChild.getBoundingClientRect().left < box.left - 4;
    const after = !!el.lastElementChild && el.lastElementChild.getBoundingClientRect().right > box.right + 4;
    setMore((was) => (was.before === before && was.after === after ? was : { before, after }));
  }, []);

  React.useEffect(() => {
    const el = row.current;
    if (!el) return undefined;
    const open = el.querySelector('[aria-current]');
    if (open) {
      const card = open.closest('li').getBoundingClientRect();
      const box = el.getBoundingClientRect();
      const inset = parseFloat(getComputedStyle(el).paddingLeft) || 0;
      if (card.right > box.right - 8) el.scrollLeft += card.left - box.left - inset;
    }
    look();
    const watch = new ResizeObserver(look);
    watch.observe(el);
    return () => watch.disconnect();
  }, [look]);
  React.useEffect(look, [look, children]);

  // As many cards as are wholly in view, and one at the least.
  function go(way) {
    const el = row.current;
    const card = el && el.firstElementChild;
    if (!card) return;
    const step = card.offsetWidth + (parseFloat(getComputedStyle(el).columnGap) || 0);
    const still = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    el.scrollBy({ left: way * step * Math.max(1, Math.floor(el.clientWidth / step) - 1), behavior: still ? 'auto' : 'smooth' });
  }

  return (
    <section className={['es-carousel', className].filter(Boolean).join(' ')} aria-label={label} {...rest}>
      <ul className="es-carousel__row" ref={row} onScroll={look}>
        {React.Children.toArray(children).map((card) => <li key={card.key}>{card}</li>)}
      </ul>
      {/* The keyboard reaches every card in turn, so the arrows stay out of its way. */}
      {more.before ? <button type="button" tabIndex={-1} className="es-carousel__go es-carousel__go--before" aria-label={previousLabel} title={previousLabel} onClick={() => go(-1)}><IconChevronLeft /></button> : null}
      {more.after ? <button type="button" tabIndex={-1} className="es-carousel__go es-carousel__go--after" aria-label={nextLabel} title={nextLabel} onClick={() => go(1)}><IconChevronRight /></button> : null}
    </section>
  );
}
