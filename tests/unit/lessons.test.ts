/** The lessons as the learning plan: each kanji once, in the order it is introduced, and a chosen lesson next. */
import { readFileSync } from 'node:fs';
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import type { IndexFile, Lesson } from '../../engine/content/types.ts';
import type { Learner } from '../../engine/core/Learner.ts';
import { getTodaysWork } from '../../engine/training/progress.ts';
import { saveChosenSymbols } from '../../engine/training/studyList.ts';
import { createLearner, loadLibrary, simulateLearner, START } from './helpers.ts';

const readContent = (name: string) => JSON.parse(readFileSync(`public/content/${name}`, 'utf8'));
const { lessons } = readContent('decks.json') as { lessons: Lesson[] };
const { symbolsByLevel } = readContent('index.json') as IndexFile;
let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary([5, 4, 3]);
});

function listFirstMet(learner: Learner, dayCount = 1): string[] {
  simulateLearner({ library, learner, dayCount, sessionsPerDay: 4, getSuccessChance: () => 1 });

  return learner.introducedSymbols;
}

describe('the lessons', () => {
  test('hold every kanji of every level exactly once, in the order of the plan', () => {
    expect(library.indexedKanjiLessons()).toEqual(lessons.map(lesson => [...lesson.symbols]));
    for (const [level, symbols] of Object.entries(symbolsByLevel)) {
      const inLessons = lessons.filter(lesson => lesson.level === Number(level)).map(lesson => lesson.symbols).join('');

      expect(inLessons).toBe(symbols);
      expect(new Set(symbols).size).toBe([...symbols].length);
    }
  });

  test('stay small, and no two have the same name within a level', () => {
    const names = lessons.map(({ level, name }) => `${level} ${name}`);

    expect(new Set(names).size).toBe(names.length);
    expect(Math.max(...lessons.filter(({ level }) => level >= 2).map(({ symbols }) => symbols.length))).toBeLessThanOrEqual(6);
  });

  test('say what their kanji have in common, with few exceptions among the hardest', () => {
    const unsorted = lessons.filter(({ name }) => name.startsWith('More Kanji'));

    expect(unsorted.every(({ level }) => level <= 1)).toBe(true);
    expect(unsorted.length / lessons.length).toBeLessThan(0.03);
  });

  test('are met one after another', () => {
    const met = listFirstMet(createLearner({ newPerDay: 5 }), 4);
    const firstLessons = lessons.slice(0, 5).map(({ symbols }) => symbols).join('');

    expect(met.length).toBeGreaterThan(8);
    expect(met.filter(symbol => !firstLessons.includes(symbol))).toEqual([]);
  });
});

describe('a lesson added to study', () => {
  const animals = lessons.find(({ name }) => name === 'Animals')!;

  test('comes next in ordinary sessions, though its level is not studied', () => {
    const learner = createLearner({ levels: [5], newPerDay: 10 });
    saveChosenSymbols(learner, [...animals.symbols], START);

    expect(getTodaysWork(library, learner, START, true).newSymbols.slice(0, 4).join('')).toBe(animals.symbols);
    // 鳥 and 魚 look alike, so one of them waits for another day.
    const met = listFirstMet(learner, 6);
    expect(met).toEqual(expect.arrayContaining([...animals.symbols]));
  });

  test('keeps to the number of new kanji a day', () => {
    const learner = createLearner({ levels: [5], newPerDay: 2 });
    saveChosenSymbols(learner, [...animals.symbols], START);

    expect(listFirstMet(learner)).toHaveLength(2);
  });
});
