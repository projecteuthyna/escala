// One-shot development warnings for contracts a component can detect but not
// enforce — a required companion prop missing, a capability silently disabling
// itself. Silence is the failure mode these exist to prevent: a cap that turns
// itself off and a list that never pages both look exactly like working code.
//
// Portable on purpose. The site builds with NODE_ENV defined; the DS preview
// and the .card.html demos have no `process` at all, and a bare reference would
// throw there. Named devWarn.js rather than warn.js so it can never collide
// with a component file on a case-insensitive filesystem.
const seen = new Set();

export function devWarn(key, message) {
  if (typeof process !== 'undefined' && process.env && process.env.NODE_ENV === 'production') return;
  if (seen.has(key)) return;
  seen.add(key);
  if (typeof console !== 'undefined' && console.warn) console.warn('[Escala] ' + message);
}
