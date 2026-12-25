/** The two readings of a kanji, asked separately, and the compounds that put them to work. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import type { Word } from '../../engine/content/types.ts';
import { isKanji } from '../../engine/core/kana.ts';
import { RandomSource } from '../../engine/core/random.ts';
import type { Skill } from '../../engine/core/skills.ts';
import { ALL_EXERCISES } from '../../engine/exercises/index.ts';
import type { ExerciseContext } from '../../engine/exercises/types.ts';
import { evaluateAnswer, isPassed } from '../../engine/questions/evaluateAnswer.ts';
import type { Question } from '../../engine/questions/types.ts';
import type { QuestionStep, SessionStep } from '../../engine/training/Session.ts';
import { createLearner, loadLibrary, simulateLearner } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary([5, 4]);
});

function ask(exerciseId: string, symbol: string, skill: Skill, wordText?: string): Question {
  const context: ExerciseContext = {
    library, random: new RandomSource(1), knownSymbols: new Set(library.getSymbolsOfLevel(5)), levels: [5, 4], confusions: {}, traps: {},
    recentWordTexts: new Set(), shownWordTexts: new Set(library.getAllWords().map(({ text }) => text)), preferredReadings: {}, onlyWordText: wordText,
  };
  const exercise = ALL_EXERCISES.find(({ id }) => id === exerciseId)!;

  return exercise.generate(context, library.get(symbol), { skill, difficulty: 0.5 })!;
}

const isRight = (question: Question, answer: string) => isPassed(evaluateAnswer(question, answer));

describe('a kanji that is a word by itself', () => {
  test.each(['type-word', 'translate'])('%s takes every reading of it', exerciseId => {
    const question = ask(exerciseId, '日', 'vocabulary', '日');

    expect(isRight(question, 'ひ')).toBe(true);
    expect(isRight(question, 'にち')).toBe(true);
    expect(isRight(question, 'nichi')).toBe(true);
    expect(isRight(question, 'つき')).toBe(false);
  });

  test('has only the reading of the word in a compound', () => {
    const question = ask('type-word', '日', 'vocabulary', '毎日');

    expect(isRight(question, 'まいにち')).toBe(true);
    expect(isRight(question, 'にち')).toBe(false);
    expect(isRight(question, 'まいひ')).toBe(false);
  });
});

describe('over seven weeks', () => {
  let steps: QuestionStep[];
  let words: Word[];

  beforeAll(() => {
    const shownWords = new Set<Word>();
    const noteWord = (step: SessionStep) => step.kind === 'word-introduction' && shownWords.add(step.word);
    steps = simulateLearner({
      library, learner: createLearner(), dayCount: 50, sessionsPerDay: 3, getSuccessChance: () => 0.9, onStep: noteWord,
    });
    words = [...shownWords].filter(({ text }) => [...text].some(isKanji));
  });

  test("asks for the on'yomi and the kun'yomi of a kanji separately", () => {
    const askedSkills = (symbol: string) => {
      const aboutReadings = steps.filter(({ exercise, question }) => exercise.id === 'type-reading' && question.symbol === symbol);

      return new Set(aboutReadings.map(({ question }) => question.skill));
    };

    for (const symbol of ['日', '人', '山', '水', '火']) {
      expect(askedSkills(symbol), symbol).toEqual(new Set(['onyomi', 'kunyomi']));
    }
  });

  test('brings mostly compounds, 火山 among them', () => {
    const compounds = words.filter(({ text }) => text.length >= 2 && [...text].every(isKanji));

    expect(compounds.length).toBeGreaterThan(words.length / 2);
    expect(compounds.map(({ text }) => text)).toContain('火山');
  });
});

test('the everyday compounds of easy kanji are in the content', () => {
  const expectedReadings = { 火力: 'かりょく', 水力: 'すいりょく', 火山: 'かざん', 火事: 'かじ', 水道: 'すいどう', 海水: 'かいすい' };

  for (const [text, reading] of Object.entries(expectedReadings)) {
    expect(library.findWord(text)?.reading).toBe(reading);
  }

  expect(library.get('水').wordTexts).toContain('水力');
});
