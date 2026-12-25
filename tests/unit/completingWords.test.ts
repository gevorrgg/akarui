/** "Complete the word", the easy question that opens each new word: it hides the reading and leaves the word's own dates alone. */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import type { ChoiceQuestion } from '../../engine/questions/types.ts';
import type { QuestionStep } from '../../engine/training/Session.ts';
import { createLearner, loadLibrary, simulateLearner } from './helpers.ts';

let library: ContentLibrary;
let steps: QuestionStep[];

beforeAll(async () => {
  library = await loadLibrary([5, 4]);
  steps = simulateLearner({ library, learner: createLearner(), dayCount: 25, sessionsPerDay: 2, getSuccessChance: () => 0.9 });
});

const listCompletions = () => steps.filter(({ exercise }) => exercise.id === 'missing-kanji');

describe('complete the word', () => {
  test('tells the reading only with the answer', () => {
    const questions = listCompletions().map(({ question }) => question as ChoiceQuestion);

    expect(questions.length).toBeGreaterThan(10);

    for (const { prompt, revealedPrompt, opensWithSpeech, symbol, options, wordText } of questions) {
      expect(options.filter(({ value }) => value !== symbol && wordText!.includes(value))).toEqual([]);
      expect(prompt).toMatchObject({ kind: 'word', blank: symbol, showsReading: false });
      expect(revealedPrompt).toMatchObject({ kind: 'word', showsReading: true });
      expect(opensWithSpeech).toBeFalsy();
    }
  });

  test('is usually the first question about a word', () => {
    const firstExerciseByWord = new Map<string, string>();

    for (const { exercise, question } of steps) {
      const isAboutKanjiWord = (exercise.testsWordReading || exercise.testsWordMeaning) && question.wordText!.length > 1;

      if (isAboutKanjiWord && !firstExerciseByWord.has(question.wordText!)) {
        firstExerciseByWord.set(question.wordText!, exercise.id);
      }
    }

    const firstExercises = [...firstExerciseByWord.values()];
    const completedFirst = firstExercises.filter(id => id === 'missing-kanji');

    expect(completedFirst.length / firstExercises.length).toBeGreaterThan(0.6);
  });

  test('says nothing about the reading, so the word is not yet scheduled by it', () => {
    const learner = createLearner();
    let checkedCount = 0;

    simulateLearner({
      library, learner, dayCount: 10, sessionsPerDay: 2, getSuccessChance: () => 1,
      onStep: () => {
        const completedOnly = learner.shownWordTexts.map(text => learner.getWordProgress(text)!).filter(({ text, meaning, reading }) => {
          return meaning !== null && reading === null && /\p{Script=Han}/u.test(text);
        });
        checkedCount += completedOnly.length;
        completedOnly.forEach(({ unaidedDayCount }) => expect(unaidedDayCount).toBe(0));
      },
    });

    expect(checkedCount).toBeGreaterThan(0);
  });

  test('does not keep a word whose kanji are all forgotten', () => {
    const learner = createLearner();
    simulateLearner({ library, learner, dayCount: 10, sessionsPerDay: 2, getSuccessChance: () => 1 });
    learner.introducedSymbols.forEach(symbol => learner.forget(symbol));

    expect(learner.shownWordTexts.filter(text => /\p{Script=Han}/u.test(text))).toEqual([]);
  });
});
