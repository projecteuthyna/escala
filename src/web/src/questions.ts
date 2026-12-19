// The survey's fixed choices: the key the server keeps for each, and the
// words a resident reads. The keys are the server's too (Surveys/Questions.cs).

export const USES: ReadonlyArray<readonly [key: string, label: string]> = [
  ['neighbors', 'Find and reach my neighbors (an opt-in directory with messaging)'],
  ['interest', 'Find people who share an interest: wine, walking, bridge, dogs, kids'],
  ['newcomers', 'Help new residents settle in, or get help settling in myself'],
  ['exchange', 'Buy, sell or give away things within the building'],
  ['recs', 'Get recommendations for contractors, cleaners, dog walkers and others who already work in the building'],
  ['away', 'Ask a neighbor to water plants, take in a pet or keep an eye on things while I’m away'],
  ['events', 'See and organize resident events and gatherings'],
  ['nearby', 'Keep up with the neighborhood: construction, street closures, new places'],
  ['answers', 'Get answers about the building and its rules in plain language'],
  ['board', 'Keep up with board decisions, building projects and the budget'],
  ['ideas', 'Suggest ideas and answer quick polls on building questions'],
  ['owners', 'Discuss building matters with other owners'],
];

export const NONE = 'none';
export const OTHER = 'other';
export const WRITTEN = 'written';

const FIXED: Record<string, string> = {
  [NONE]: 'None of these',
  [OTHER]: 'Something else',
  [WRITTEN]: 'What I wrote in the first question',
};

export function labelOf(key: string): string {
  return USES.find(([k]) => k === key)?.[1] ?? FIXED[key] ?? key;
}

export function el<T extends HTMLElement>(id: string): T {
  const found = document.getElementById(id);
  if (!found) throw new Error(`#${id} is missing from the page`);
  return found as T;
}
