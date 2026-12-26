import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import type { Character, Script } from '../../engine/content/types.ts';
import { toHiragana, toRomaji } from '../../engine/core/kana.ts';
import { RandomSource } from '../../engine/core/random.ts';
import { ALL_EXERCISES, findExercise, listExercises } from '../../engine/exercises/index.ts';
import { getAllReadings } from '../../engine/exercises/readings.ts';
import type { Exercise, ExerciseContext } from '../../engine/exercises/types.ts';
import { evaluateAnswer, getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { meaningsOverlap } from '../../engine/questions/meanings.ts';
import type { Question } from '../../engine/questions/types.ts';
import { loadLibrary } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary();
});

function createContext(script: Script, seed: number): ExerciseContext {
  const random = new RandomSource(seed);
  const characters = script === 'kanji' ? library.getKanjiOfLevel(5) : [...library.getKana('hiragana'), ...library.getKana('katakana')];

  return {
    library,
    random,
    knownSymbols: new Set(characters.map(character => character.symbol)),
    levels: [5, 4],
    confusions: {},
    traps: {},
    recentWordTexts: new Set(),
    shownWordTexts: new Set(library.getAllWords().map(word => word.text)),
    preferredReadings: {},
  };
}

function getCharacters(script: Script): Character[] {
  if (script !== 'kanji') {
    return library.getKana(script);
  }

  const rareKanji = library.getKanjiOfLevel(1).filter((_, index) => index % 12 === 0);
  const beyondJlpt = library.getKanjiOfLevel(0).filter((_, index) => index % 40 === 0);

  return [...library.getKanjiOfLevel(5), ...library.getKanjiOfLevel(4), ...rareKanji, ...beyondJlpt];
}

function checkOptions(question: Question, character: Character): void {
  if (question.kind !== 'choice' && question.kind !== 'selection') {
    return;
  }

  const values = question.options.map(option => option.value);
  const labels = question.options.map(option => option.label);
  expect(new Set(values).size, 'option values repeat').toBe(values.length);
  expect(new Set(labels).size, `option labels repeat: ${labels}`).toBe(labels.length);

  if (question.kind === 'choice') {
    expect(values).toContain(question.solution);
    expect(values).toHaveLength(4);
  } else {
    expect(values).toEqual(expect.arrayContaining(question.solutions));
    expect(question.solutions).toContain(character.symbol);
  }
}

/** No wrong option may be defensible as right. */
function checkWrongOptions(question: Question, exercise: Exercise, character: Character): void {
  if (question.kind !== 'choice') {
    return;
  }

  const wrongOptions = question.options.filter(option => option.value !== question.solution);

  if (['on-choice', 'kun-choice', 'phonetic'].includes(exercise.id)) {
    const validReadings = getAllReadings(character);
    const validWrongOptions = wrongOptions.filter(option => validReadings.has(toHiragana(option.value)));
    expect(validWrongOptions, `${character.symbol} can be read like a wrong option`).toEqual([]);
  }

  if (['kanji-meaning', 'meaning-kanji', 'spot-kanji', 'true-false'].includes(exercise.id)) {
    const overlapping = wrongOptions.filter(option => meaningsOverlap(library.get(option.value).meanings, character.meanings));
    expect(overlapping, `${character.symbol} shares a meaning with a wrong option`).toEqual([]);
  }
}

describe('four choices even when only the target was shown', () => {
  test.each([
    ['kanji-meaning', '日', 'meaning', undefined],
    ['true-false', '日', 'recognition', undefined],
    ['spot-kanji', '火', 'recognition', undefined],
    ['spot-kana', 'きゃ', 'recognition', undefined],
    ['kana-romaji', 'じ', 'recognition', undefined],
    ['listen-kana', 'ヅ', 'listening', undefined],
    ['reading-in-word', '日', 'kunyomi', '日'],
    ['reading-in-word', '山', 'onyomi', '火山'],
    ['okurigana', '食', 'kunyomi', '食べる'],
    ['minimal-pair', '日', 'listening', '日'],
    ['listen-kana-word', 'パ', 'listening', 'パン'],
    ['compound-reading', '火', 'vocabulary', '火山'],
    ['word-meaning', '学', 'vocabulary', '学校'],
    ['everyday-word-meaning', 'こ', 'vocabulary', 'これ'],
  ] as const)('%s for %s', (id, symbol, skill, onlyWordText) => {
    const character = library.get(symbol);
    const context: ExerciseContext = {
      library, random: new RandomSource(7), knownSymbols: new Set([symbol]), levels: [5],
      confusions: {}, traps: {}, recentWordTexts: new Set(), preferredReadings: {},
      onlyWordText, shownWordTexts: new Set(onlyWordText ? [onlyWordText] : []),
    };
    const exercise = findExercise(id)!;

    for (const difficulty of [0, 1]) {
      const question = exercise.generate(context, character, { skill, difficulty });

      if (question?.kind !== 'choice') {
        throw new Error(`Missing choice for ${symbol} at difficulty ${difficulty}`);
      }

      checkOptions(question, character);
      checkWrongOptions(question, exercise, character);
      const correct = question.options.filter(option => evaluateAnswer(question, option.value).score === 1);
      expect(correct).toHaveLength(1);
      const wrong = question.options.filter(option => option.value !== question.solution);

      if (id === 'reading-in-word' && onlyWordText === '日') {
        expect(wrong.some(option => getAllReadings(character).has(toHiragana(option.value)))).toBe(false);
      }

      if (id === 'reading-in-word' && onlyWordText === '火山') {
        expect(wrong.map(option => toHiragana(option.value))).not.toContain('ざん');
      }

      if (id === 'okurigana') {
        expect(wrong.some(option => library.findWord(option.value))).toBe(false);
      }

      if (id === 'listen-kana-word' || id === 'minimal-pair' || id === 'listen-kana') {
        expect(new Set(question.options.map(option => toRomaji(option.value))).size).toBe(4);
      }
    }
  });
});

describe.each<Script>(['kanji', 'hiragana', 'katakana'])('%s questions', script => {
  // Everyday words are no character's; everydayWords.test.ts checks them.
  const aboutCharacters = listExercises(script).filter(({ isAboutEverydayWords }) => !isAboutEverydayWords);

  test.each(aboutCharacters.map(exercise => [exercise.id, exercise] as const))('%s', (_id, exercise) => {
    const context = createContext(script, 7);
    let questionCount = 0;

    for (const character of getCharacters(script)) {
      for (const difficulty of [0.1, 0.5, 0.95]) {
        const applicableSkills = library.getSkills(character).filter(skill => exercise.targetSkills.includes(skill));

        for (const skill of applicableSkills) {
          const question = exercise.generate(context, character, { skill, difficulty });

          if (!question) {
            continue;
          }

          questionCount += 1;
          expect(question.symbol).toBe(character.symbol);
          expect(question.skill).toBe(skill);
          expect(evaluateAnswer(question, getPerfectAnswer(question)).score, `perfect answer for ${character.symbol}`).toBe(1);
          checkOptions(question, character);
          checkWrongOptions(question, exercise, character);
        }
      }
    }

    expect(questionCount).toBeGreaterThan(10);
  });
});

test('every exercise describes itself', () => {
  for (const exercise of ALL_EXERCISES) {
    expect(exercise.description.length).toBeGreaterThan(20);
    expect(exercise.cognitiveLoad).toBeGreaterThanOrEqual(1);
    expect(exercise.cognitiveLoad).toBeLessThanOrEqual(5);
    expect(exercise.targetSkills.length).toBeGreaterThan(0);
  }
});
