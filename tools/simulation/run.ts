/**
 * Studies 90 simulated days with an engine, for weak, medium and strong people and several seeds:
 *
 *   node tools/simulation/run.ts [folder] [new per day] [weak | medium | strong | poor-hand | all] [kanji | hiragana | katakana]
 *
 * The folder is this project unless another checkout is named, such as an older version to compare
 * with. A simulation finds piled-up reviews and gaps in the plan. It does not prove that people learn better.
 */
import { average, sum } from '../../engine/core/numbers.ts';
import { PEOPLE } from './HumanMemory.ts';
import { loadEngine, studyDays, type StudyResult } from './studyDays.ts';

const DAY_COUNT = 90;
const SEEDS = [1, 2, 3];

function averageOf(results: StudyResult[], getValue: (result: StudyResult) => number): string {
  return average(results.map(getValue)).toFixed(0);
}

function averageOverDays(result: StudyResult, from: number, to: number, getValue: (day: StudyResult['days'][number]) => number): number {
  return average(result.days.slice(from, to).map(getValue));
}

const root = process.argv[2] ?? '.';
const newPerDay = Number(process.argv[3] ?? 10);
const engine = await loadEngine(root);

const onlyPerson = process.argv[4];
const script = process.argv[5] ?? 'kanji';

if (script !== 'kanji' && script !== 'hiragana' && script !== 'katakana') {
  throw new Error('Choose kanji, hiragana or katakana.');
}

for (const person of PEOPLE.filter(({ name }) => !onlyPerson || onlyPerson === 'all' || name === onlyPerson)) {
  const results = SEEDS.map(seed => studyDays(engine, person, seed, DAY_COUNT, newPerDay, script));

  console.log([
    person.name.padEnd(9),
    `characters met ${averageOf(results, result => result.introducedCount)}`,
    `known ${averageOf(results, result => result.knownCharacterCount)}`,
    `writable ${averageOf(results, result => result.writableCharacterCount)}`,
    `words known ${averageOf(results, result => result.knownWordCount)}`,
    `compounds ${averageOf(results, result => result.knownCompoundCount)}`,
    `answers/day ${averageOf(results, result => averageOverDays(result, 0, DAY_COUNT, day => day.answerCount))}`,
    `minutes/day ${averageOf(results, result => averageOverDays(result, 0, DAY_COUNT, day => day.minutes))}`,
    `right ${averageOf(results, result => 100 * sum(result.days.map(day => day.correctCount)) / sum(result.days.map(day => day.answerCount)))}%`,
    `overdue on days 26-30: ${averageOf(results, result => averageOverDays(result, 25, 30, day => day.overdueCount))}`,
    `56-60: ${averageOf(results, result => averageOverDays(result, 55, 60, day => day.overdueCount))}`,
    `86-90: ${averageOf(results, result => averageOverDays(result, 85, 90, day => day.overdueCount))}`,
    `never seen ${averageOf(results, result => result.unseenCount)}`,
  ].join(' | '));
}
