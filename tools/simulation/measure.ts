/** Emit one JSON record per seed as each run finishes, suitable for paired, reproducible comparisons. */
import { PEOPLE } from './HumanMemory.ts';
import { loadEngine, studyDays } from './studyDays.ts';

const root = process.argv[2] ?? '.';
const selectedScript = process.argv[3] ?? 'all';
const selectedPerson = process.argv[4] ?? 'all';
const engine = await loadEngine(root);

for (const script of ['katakana', 'hiragana', 'kanji'] as const) {
  if (selectedScript !== 'all' && script !== selectedScript) {
    continue;
  }

  for (const person of PEOPLE) {
    if (selectedPerson !== 'all' && person.name !== selectedPerson) {
      continue;
    }

    for (const seed of [1, 2, 3]) {
      const result = studyDays(engine, person, seed, 90, 10, script);
      console.log(JSON.stringify({ script, person: person.name, seed, ...result }));
    }
  }
}
